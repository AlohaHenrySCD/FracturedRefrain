using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.Foundry;

// Terraria characters own their inventory. The server authorizes each reward at the
// station, then records the receipt only after the owning client has inserted it.
public sealed class FoundryDelivery : ModPlayer
{
    private const byte AlreadyDelivered = byte.MaxValue;
    private readonly HashSet<string> delivered = new(StringComparer.OrdinalIgnoreCase);
    private int offered;

    public override void Load() => PacketHandler.Register(PacketType.FoundryReceipt, Receive);
    public override void PlayerDisconnect() => offered = 0;
    public override void OnEnterWorld() => offered = 0;

    public override void SaveData(TagCompound tag)
    {
        if (delivered.Count > 0) tag["FoundryDelivered"] = new List<string>(delivered);
    }

    public override void LoadData(TagCompound tag) => delivered.UnionWith(tag.GetList<string>("FoundryDelivered"));

    private static int TypeFor(int reward) => reward switch
    {
        0 => ModContent.ItemType<EmployeeBadge>(),
        1 => ModContent.ItemType<ForgeArms.FurnaceBellows>(),
        2 => ModContent.ItemType<ForgeArms.ObsidianChandelier>(),
        _ => throw new ArgumentOutOfRangeException(nameof(reward))
    };

    internal static ModPacket Notice(byte code)
    {
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.FoundryReceipt);
        packet.Write(code);
        return packet;
    }

    internal void Offer(byte mask)
    {
        offered |= mask;
        if (Main.netMode == NetmodeID.Server) Notice(mask).Send(Player.whoAmI);
        else Deposit(mask);
    }

    private static void Receive(BinaryReader reader, int sender, int size)
    {
        if (!ShatteredFirmamentSystem.InMainWorld) return;
        if (Main.netMode == NetmodeID.Server)
        {
            if (size != 3 || !Expedition.Connected(sender)) return;
            Player p = Main.player[sender];
            if (p.active) p.GetModPlayer<FoundryDelivery>().Acknowledge(reader.ReadByte(), reader.ReadByte());
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient || Main.gameMenu || !Main.LocalPlayer.active) return;
        if (size == 6)
            FoundryWorld.LockSurvey(reader.ReadByte(), reader.ReadInt16(), reader.ReadInt16());
        else if (size == 2)
        {
            byte mask = reader.ReadByte();
            if (mask is 1 or 2 or 4 or 6) Main.LocalPlayer.GetModPlayer<FoundryDelivery>().Deposit(mask);
        }
    }

    private void Deposit(byte mask)
    {
        if (Player.dead || Player.ghost) return;
        string owner = Main.ActiveWorldFileData.UniqueId.ToString("N") + "/" + Player.name.Trim();
        int due = WorkshopRules.Missing(delivered, owner, mask);
        for (byte reward = 0; reward < 3; reward++)
        {
            int bit = 1 << reward;
            if ((mask & bit) == 0) continue;
            byte slot = AlreadyDelivered;
            if ((due & bit) != 0)
            {
                int free = Array.FindIndex(Player.inventory, 0, 50, item => item.IsAir);
                if (free < 0)
                {
                    Expedition.Tell(Player, "MakeRoom");
                    return;
                }
                slot = (byte)free;
                if (!WorkshopRules.Deliver(delivered, owner, reward, () =>
                    {
                        Player.inventory[free] = new Item(TypeFor(reward));
                        return !Player.inventory[free].IsAir;
                    })) return;
                Recipe.FindRecipes(canDelayCheck: true);
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: slot);
            }
            if (Main.netMode == NetmodeID.SinglePlayer) Acknowledge(reward, slot);
            else
            {
                ModPacket ack = Notice(reward);
                ack.Write(slot);
                ack.Send();
            }
        }
        Expedition.Tell(Player, mask == 1 ? "Bunk" : due == 0 ? "Empty" : "Pair");
    }

    private void Acknowledge(byte reward, byte slot)
    {
        if (reward > 2) return;
        // 255 only closes a prior delivery whose acknowledgment was lost. An
        // acknowledgment can only waive one's own offer, never create an item.
        bool confirmed = slot == AlreadyDelivered || slot < 50 &&
            Player.inventory[slot].type == TypeFor(reward) && Player.inventory[slot].stack == 1;
        if (WorkshopRules.Accept(ref offered, reward, confirmed)) Workshop.Confirm(Player, reward);
    }
}
