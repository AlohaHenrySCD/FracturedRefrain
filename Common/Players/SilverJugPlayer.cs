using System;
using System.Collections.Generic;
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
    private Order? reserved;
    private uint reservedAt;
    private uint nextCheck;
    private readonly HashSet<Guid> awaitingAck = new();
    private enum Action : byte { Begin, Commit, Query, Ack }

    private readonly record struct Order(int Id, byte Slot, bool Pour, Point At, Guid Receipt)
    {
        internal void Send(Action action)
        {
            ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
            packet.Write((byte)PacketType.SilverJugTransfer);
            packet.Write(Id);
            packet.Write(Slot);
            packet.Write((byte)((Pour ? 1 : 0) | ((int)action << 1)));
            packet.Write((short)At.X);
            packet.Write((short)At.Y);
            packet.Write(Receipt.ToByteArray());
            packet.Send();
        }
    }

    private static int JugType(bool full) => full ? ModContent.ItemType<FilledSilverJug>() : ModContent.ItemType<SilverJug>();

    private bool Ready(int slot) => (uint)slot < 50 && Player.selectedItem == slot && Player.active &&
        !Player.dead && !Player.ghost && !Player.noItems && !Player.CCed && ShatteredFirmamentSystem.InMainWorld;

    private bool Begin(int slot, bool pour)
    {
        if (!Ready(slot) || Player.inventory[slot].type != JugType(pour) || Player.inventory[slot].stack != 1 ||
            Player.inventory[slot].ModItem is not SilverJug jug || jug.Receipt != Guid.Empty ||
            lastAction.HasValue && unchecked(Main.GameUpdateCount - lastAction.Value) < 20)
            return false;
        lastAction = Main.GameUpdateCount;
        return true;
    }

    internal void Use(Item item, Point at)
    {
        int slot = Player.selectedItem;
        bool pour = item.type == JugType(true);
        if (Main.netMode == NetmodeID.Server || Player.HeldItem != item ||
            item.ModItem is not SilverJug jug || jug.Receipt != Guid.Empty)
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

        // The tagged original is the escrow. Never turn it into a spendable
        // empty/full jug based on a local timeout or a stale inventory slot.
        var order = new Order(++serial, (byte)slot, pour, at, Guid.NewGuid());
        NetMessage.SendData(MessageID.PlayerControls, number: Player.whoAmI);
        Sync(slot);
        order.Send(Action.Begin);
        jug.Receipt = order.Receipt;
        jug.World = Main.ActiveWorldFileData.UniqueId;
        Sync(slot);
        order.Send(Action.Commit);
        nextCheck = 119;
    }

    public override void OnEnterWorld() => Reset();
    public override void PlayerDisconnect() => Reset();

    private void Reset()
    {
        reserved = null;
        serial = 0;
        lastAction = null;
        nextCheck = 0;
        awaitingAck.Clear();
    }

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;
        if (Player.HeldItem.ModItem is SilverJug held && held.Receipt != Guid.Empty)
            Player.noThrow = 2;
        if (nextCheck > 0)
        {
            nextCheck--;
            return;
        }
        nextCheck = 119;
        for (byte i = 0; i < 50; i++)
        {
            Item item = Player.inventory[i];
            if (item.ModItem is not SilverJug jug || jug.Receipt == Guid.Empty ||
                jug.World != Main.ActiveWorldFileData.UniqueId)
                continue;

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                Guid id = jug.Receipt;
                bool committed = SilverJugReceipts.TryGet(id, out bool pour);
                if (committed && pour != (jug is FilledSilverJug))
                    continue;
                Resolve(item, committed);
                SilverJugReceipts.Acknowledge(id);
            }
            else if (Netplay.Connection is { IsActive: true, State: 10 } && !Netplay.Disconnect)
            {
                Sync(i);
                new Order(0, i, jug is FilledSilverJug, default, jug.Receipt).Send(Action.Query);
            }
        }
    }

    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) =>
        item.ModItem is not SilverJug jug || jug.Receipt == Guid.Empty;

    private void Sync(int slot) => NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: slot);

    internal static void Handle(BinaryReader reader, int sender, PacketType type, int size)
    {
        if (Main.netMode == NetmodeID.Server && type == PacketType.SilverJugTransfer && size == 27 &&
            (uint)sender < Main.maxPlayers && Netplay.Clients[sender].State == 10 && !Netplay.Clients[sender].PendingTermination)
        {
            int id = reader.ReadInt32();
            byte slot = reader.ReadByte(), flags = reader.ReadByte();
            Point at = new(reader.ReadInt16(), reader.ReadInt16());
            Guid receipt = new(reader.ReadBytes(16));
            if (slot >= 50 || flags > 7 || receipt == Guid.Empty || (flags < 4 ? id <= 0 : id != 0))
                return;
            Main.player[sender].GetModPlayer<SilverJugPlayer>().Receive(
                new Order(id, slot, (flags & 1) != 0, at, receipt), (Action)(flags >> 1));
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && type == PacketType.SilverJugResult && size == 19)
        {
            Guid receipt = new(reader.ReadBytes(16));
            byte slot = reader.ReadByte(), result = reader.ReadByte();
            if (receipt != Guid.Empty && slot < 50 && result <= (byte)JugResult.Interrupted)
                Main.LocalPlayer.GetModPlayer<SilverJugPlayer>().Finish(receipt, slot, (JugResult)result);
        }
    }

    private static bool Matches(Item item, Guid id) => item.stack == 1 && item.ModItem is SilverJug jug &&
        jug.Receipt == id && jug.World == Main.ActiveWorldFileData.UniqueId;

    private void Receive(Order order, Action action)
    {
        if (!ShatteredFirmamentSystem.InMainWorld)
            return;
        if (action == Action.Ack)
        {
            if (awaitingAck.Remove(order.Receipt))
                SilverJugReceipts.Acknowledge(order.Receipt);
            return;
        }
        if (action == Action.Begin)
        {
            if (order.Id <= serial)
                return;
            serial = order.Id;
            reserved = Begin(order.Slot, order.Pour) ? order : null;
            reservedAt = Main.GameUpdateCount;
            return;
        }

        Item debit = Player.inventory[order.Slot];
        if (!Matches(debit, order.Receipt) || debit.type != JugType(order.Pour))
            return;

        // A query closes an incomplete order. A late Commit can only replay
        // the existing result, never run the liquid transfer a second time.
        bool committed = SilverJugReceipts.TryGet(order.Receipt, out bool pour);
        if (committed && pour != order.Pour)
            return;
        JugResult result = committed ? JugResult.Success : JugResult.Interrupted;
        if (reserved is Order issued && issued.Receipt == order.Receipt)
        {
            reserved = null;
            if (action == Action.Commit && issued == order && result != JugResult.Success &&
                unchecked(Main.GameUpdateCount - reservedAt) <= 120 && Ready(order.Slot))
            {
                result = SilverJugPool.Transfer(Player, order.At, order.Pour);
                if (result == JugResult.Success)
                    SilverJugReceipts.Commit(order.Receipt, order.Pour);
            }
        }
        if (result == JugResult.Success)
            awaitingAck.Add(order.Receipt);
        ModPacket reply = Mod.GetPacket();
        reply.Write((byte)PacketType.SilverJugResult);
        reply.Write(order.Receipt.ToByteArray());
        reply.Write(order.Slot);
        reply.Write((byte)result);
        reply.Send(Player.whoAmI);
    }

    private static void Resolve(Item item, bool success)
    {
        var jug = (SilverJug)item.ModItem;
        jug.World = jug.Receipt = Guid.Empty;
        if (success)
            item.ChangeItemType(JugType(jug is not FilledSilverJug));
        Recipe.FindRecipes(canDelayCheck: true);
    }

    private void Finish(Guid receipt, byte originalSlot, JugResult result)
    {
        if (!ShatteredFirmamentSystem.InMainWorld)
            return;
        int slot = Array.FindIndex(Player.inventory, 0, 50, item => Matches(item, receipt));
        Item item = slot >= 0 ? Player.inventory[slot] : Main.mouseItem;
        if (!Matches(item, receipt))
            return; // The jug can be in a chest. Query when it is carried again.
        bool pour = item.ModItem is FilledSilverJug;
        Resolve(item, result == JugResult.Success);
        if (slot >= 0)
            Sync(slot);
        new Order(0, originalSlot, pour, default, receipt).Send(Action.Ack);
        Report(result, pour);
    }

    private static void Report(JugResult result, bool pour)
    {
        if (result == JugResult.Success)
            SoundEngine.PlaySound(pour ? SoundID.Splash : SoundID.Item3, Main.LocalPlayer.Center);
        else
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.SilverJug." + result), Color.Thistle);
    }
}
