using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Consumables;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class LoongInvestigationSystem : ModSystem
{
    private static readonly uint?[] lastUse = new uint?[Main.maxPlayers];
    private static int pendingSlot = -1;

    public override void ClearWorld()
    {
        Array.Clear(lastUse);
        pendingSlot = -1;
    }

    // A torn map or a stranger is still visible, but only mercy grants the ordinary clue.
    private static bool Eligible => AzureLoongWorldSystem.Fate switch
    {
        AzureLoongFate.None => Main.hardMode,
        AzureLoongFate.Slain or AzureLoongFate.Spared => true,
        _ => false,
    };

    private static bool CanInspect(Player player, int slot)
    {
        if (!NPC.downedBoss2 || !player.active || player.dead || player.ghost || player.CCed || player.noItems ||
            (uint)slot >= 50 || player.inventory[slot].type != ModContent.ItemType<LoongSummonCharm>() ||
            player.inventory[slot].stack != 1)
            return false;
        ref uint? last = ref lastUse[player.whoAmI];
        if (last.HasValue && unchecked(Main.GameUpdateCount - last.Value) < 45)
            return false;
        last = Main.GameUpdateCount;
        return true;
    }

    internal static void Inspect(Player player, int slot)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer || !CanInspect(player, slot))
            return;
        pendingSlot = -1;
        if (!ShatteredFirmamentSystem.InMainWorld || !Eligible || !ShimmerShore.TryFind(player, out Point shore))
        {
            string hint = !ShatteredFirmamentSystem.InMainWorld ? "Distant" : !Eligible ? "Quiet" : "Bank";
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.LoongStory." + hint), Color.Aquamarine);
            return;
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (AzureLoongWorldSystem.Fate == AzureLoongFate.Spared)
                InvestigationWorldSystem.TryRecord(InvestigationClue.AzureLoongFate);
            LoongReflection.Show(shore, AzureLoongWorldSystem.Fate);
            return;
        }

        pendingSlot = slot;
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, slot);
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LoongInspect);
        packet.Write((byte)slot);
        packet.Send();
    }

    internal static void Handle(BinaryReader reader, int whoAmI, PacketType type, int size)
    {
        if (!ShatteredFirmamentSystem.InMainWorld || !Eligible)
            return;
        if (Main.netMode == NetmodeID.Server && type == PacketType.LoongInspect && size == 2 &&
            (uint)whoAmI < Main.maxPlayers && Netplay.Clients[whoAmI].State == 10)
        {
            Player player = Main.player[whoAmI];
            byte slot = reader.ReadByte();
            if (!CanInspect(player, slot) || !ShimmerShore.TryFind(player, out Point shore))
                return;
            // Ownership of the clue is shared. Each visitor still sees their own reflection.
            if (AzureLoongWorldSystem.Fate == AzureLoongFate.Spared)
                InvestigationWorldSystem.TryRecord(InvestigationClue.AzureLoongFate);
            ModPacket reply = ModContent.GetInstance<FracturedRefrain>().GetPacket();
            reply.Write((byte)PacketType.LoongReflection);
            reply.Write(slot);
            reply.Write((byte)AzureLoongWorldSystem.Fate);
            reply.Write((short)shore.X);
            reply.Write((short)shore.Y);
            reply.Send(whoAmI);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && type == PacketType.LoongReflection && size == 7)
        {
            int slot = reader.ReadByte();
            AzureLoongFate fate = (AzureLoongFate)reader.ReadByte();
            Point shore = new(reader.ReadInt16(), reader.ReadInt16());
            Player player = Main.LocalPlayer;
            if (pendingSlot != slot || fate != AzureLoongWorldSystem.Fate || !player.active || player.dead ||
                lastUse[player.whoAmI] is not uint last || unchecked(Main.GameUpdateCount - last) > 240 ||
                !WorldGen.InWorld(shore.X, shore.Y, 2) || !player.WithinRange(shore.ToWorldCoordinates(), ShimmerShore.Range + 48))
                return;
            pendingSlot = -1;
            LoongReflection.Show(shore, fate);
        }
    }
}
