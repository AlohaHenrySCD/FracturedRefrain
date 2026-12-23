using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Tools;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SilverJugPlayer : ModPlayer
{
    private int serial;
    private uint? lastAction;
    private object pending;
    private bool pouring;
    private int pendingSlot;
    private Order? reserved;
    private uint reservedAt;

    private readonly record struct Order(int Id, byte Slot, bool Pour, Point At)
    {
        internal void Send(bool paid)
        {
            ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
            packet.Write((byte)PacketType.SilverJugTransfer);
            packet.Write(Id);
            packet.Write(Slot);
            packet.Write((byte)((Pour ? 1 : 0) | (paid ? 2 : 0)));
            packet.Write((short)At.X);
            packet.Write((short)At.Y);
            packet.Send();
        }
    }

    private static int JugType(bool full) => full ? ModContent.ItemType<FilledSilverJug>() : ModContent.ItemType<SilverJug>();

    private bool Ready(int slot) => (uint)slot < 50 && Player.selectedItem == slot && Player.active &&
        !Player.dead && !Player.ghost && !Player.noItems && !Player.CCed && ShatteredFirmamentSystem.InMainWorld;

    private bool Begin(int slot, bool pour)
    {
        if (!Ready(slot) || Player.inventory[slot].type != JugType(pour) || Player.inventory[slot].stack != 1 ||
            lastAction.HasValue && unchecked(Main.GameUpdateCount - lastAction.Value) < 20)
            return false;
        lastAction = Main.GameUpdateCount;
        return true;
    }

    internal void Use(Item item, Point at)
    {
        int slot = Player.selectedItem;
        bool pour = item.type == JugType(true);
        if (Main.netMode == NetmodeID.Server || pending != null || Player.HeldItem != item)
            return;
        if (!Begin(slot, pour))
        {
            Report(JugResult.Interrupted, pour);
            return;
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            JugResult result = SilverJugPool.Transfer(Player, at, pour);
            if (result == JugResult.Success)
            {
                item.ChangeItemType(JugType(!pour));
                Recipe.FindRecipes(canDelayCheck: true);
            }
            Report(result, pour);
            return;
        }

        if (Netplay.Disconnect || Netplay.Connection is not { IsActive: true, State: 10 } ||
            serial == int.MaxValue || !WorldGen.InWorld(at.X, at.Y, 10))
        {
            Report(JugResult.Blocked, pour);
            return;
        }

        // Native inventory is owner-written. Send both states in order, without waiting
        // a round trip in which the owner could move or spend the same full jug twice.
        var order = new Order(++serial, (byte)slot, pour, at);
        NetMessage.SendData(MessageID.PlayerControls, number: Player.whoAmI);
        Sync(slot);
        order.Send(false);
        if (pour)
            item.ChangeItemType(JugType(false));
        // Keep the physical container in the player's possession even if disconnected.
        // A lost reply never authorizes minting a full jug.
        ((SilverJug)item.ModItem).TransferTag = pending = new object();
        pouring = pour;
        pendingSlot = slot;
        Sync(slot);
        order.Send(true);
    }

    public override void OnEnterWorld()
    {
        pending = null;
        lastAction = null;
    }

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer || pending == null)
            return;
        if (lastAction is uint start && unchecked(Main.GameUpdateCount - start) > 600)
        {
            pending = null;
            Report(JugResult.Interrupted, pouring);
        }
        else if (IsPending(Player.HeldItem))
            Player.noThrow = 2;
    }

    private bool IsPending(Item item) => pending != null && item.type == JugType(false) &&
        item.stack == 1 && item.ModItem is SilverJug jug && jug.TransferTag == pending;

    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) => !IsPending(item);

    private void Sync(int slot) => NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: slot);

    internal static void Handle(BinaryReader reader, int sender, PacketType type, int size)
    {
        if (Main.netMode == NetmodeID.Server && type == PacketType.SilverJugTransfer && size == 11 &&
            (uint)sender < Main.maxPlayers && Netplay.Clients[sender].State == 10 && !Netplay.Clients[sender].PendingTermination)
        {
            int id = reader.ReadInt32();
            byte slot = reader.ReadByte(), flags = reader.ReadByte();
            Point at = new(reader.ReadInt16(), reader.ReadInt16());
            if (id <= 0 || slot >= 50 || flags > 3)
                return;
            Main.player[sender].GetModPlayer<SilverJugPlayer>().Receive(
                new Order(id, slot, (flags & 1) != 0, at), (flags & 2) != 0);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && type == PacketType.SilverJugResult && size == 7)
        {
            int id = reader.ReadInt32();
            byte slot = reader.ReadByte(), result = reader.ReadByte();
            if (result <= (byte)JugResult.Interrupted)
                Main.LocalPlayer.GetModPlayer<SilverJugPlayer>().Finish(id, slot, (JugResult)result);
        }
    }

    private void Receive(Order order, bool paid)
    {
        if (!paid)
        {
            if (order.Id <= serial)
                return;
            serial = order.Id;
            reserved = Begin(order.Slot, order.Pour) ? order : null;
            reservedAt = Main.GameUpdateCount;
            return;
        }

        if (order.Id != serial)
            return;
        Item debit = Player.inventory[order.Slot];
        bool accepted = reserved == order && unchecked(Main.GameUpdateCount - reservedAt) <= 120 &&
            Ready(order.Slot) && debit.type == JugType(false) && debit.stack == 1;
        reserved = null;
        JugResult result = accepted ? SilverJugPool.Transfer(Player, order.At, order.Pour) : JugResult.Interrupted;
        ModPacket reply = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        reply.Write((byte)PacketType.SilverJugResult);
        reply.Write(order.Id);
        reply.Write(order.Slot);
        reply.Write((byte)result);
        reply.Send(Player.whoAmI);
    }

    private void Finish(int id, int slot, JugResult result)
    {
        if (pending == null || id != serial || slot != pendingSlot)
            return;
        // Never overwrite a different jug (or any other item) moved into the original slot.
        if ((result == JugResult.Success) != pouring)
        {
            if (IsPending(Main.mouseItem))
                Main.mouseItem.ChangeItemType(JugType(true));
            else
            {
                slot = System.Array.FindIndex(Player.inventory, 0, 50, IsPending);
                if (slot >= 0)
                {
                    Player.inventory[slot].ChangeItemType(JugType(true));
                    Sync(slot);
                }
                else
                    result = JugResult.Interrupted;
            }
        }
        pending = null;
        Recipe.FindRecipes(canDelayCheck: true);
        Report(result, pouring);
    }

    private static void Report(JugResult result, bool pour)
    {
        if (result == JugResult.Success)
            SoundEngine.PlaySound(pour ? SoundID.Splash : SoundID.Item3, Main.LocalPlayer.Center);
        else
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.SilverJug." + result), Color.Thistle);
    }
}
