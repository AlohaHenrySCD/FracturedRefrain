using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Tools;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class PacketHandler
{
    internal static void Request(PacketType type, AzureLoongFate choice = AzureLoongFate.None)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Dispatch(Main.LocalPlayer, type, choice);
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        if (type == PacketType.AzureLoongFateChoice)
            packet.Write((byte)choice);
        packet.Send();
    }

    internal static void RequestLibrary(PacketType type, int x, int y)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        packet.Write((short)x);
        packet.Write((short)y);
        packet.Send();
    }

    internal static void ReportCounterHit(int index, int encounterId, int attackSeq)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.BlankNotebookCounterHit);
        packet.Write((byte)index);
        packet.Write(encounterId);
        packet.Write(attackSeq);
        packet.Send();
    }

    internal static void Notify(PacketType type, int recipient = -1)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        packet.Send(recipient);
    }

    internal static void Handle(BinaryReader reader, int whoAmI)
    {
        if (Main.netMode == NetmodeID.SinglePlayer || (Main.netMode == NetmodeID.Server && (uint)whoAmI >= Main.maxPlayers))
            return;

        // tML passes the entire MessageBuffer. Its Length includes unrelated packets.
        // Read the frame size before consuming any payload (ushort, message ID, mod ID).
        Stream stream = reader.BaseStream;
        long start = stream.Position;
        int header = 3 + (ModNet.NetModCount < 256 ? 1 : 2);
        if (start < header)
            return;
        stream.Position -= header;
        int size = reader.ReadUInt16() - header;
        stream.Position = start;
        if (size is not (1 or 2 or 5 or 7 or 10 or 11 or 19) || start + size > stream.Length)
            return;

        PacketType type = (PacketType)reader.ReadByte();
        if (type is PacketType.SkyAiChallenge or PacketType.SkyAiEvent or PacketType.SkyAiAck or
            PacketType.GlitchAltarPlace or PacketType.GlitchKingSync)
        {
            SkyAiPackets.Handle(reader, whoAmI, type, size);
            return;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (size == 1 && type == PacketType.FirmamentBurst)
                FirmamentEffects.Play();
            if (size == 1 && type == PacketType.FirmamentExit)
                ShatteredFirmamentSystem.Exit();
            return;
        }
        if (type == PacketType.BlankNotebookCounterHit)
        {
            if (size != 10)
                return;
            int index = reader.ReadByte();
            int encounterId = reader.ReadInt32();
            int attackSeq = reader.ReadInt32();
            if (index < Main.maxNPCs && Main.npc[index].active && Main.npc[index].ModNPC is SketchPapalotlNPC mask)
                mask.Report(Main.player[whoAmI], encounterId, attackSeq);
            return;
        }
        if (type is PacketType.NeutroniumDismantle or PacketType.GrandLibraryBookshelfToggle or PacketType.GrandLibraryBuildStructure)
        {
            if (size != 5)
                return;
            Player player = Main.player[whoAmI];
            int x = reader.ReadInt16(), y = reader.ReadInt16();
            if (type == PacketType.NeutroniumDismantle)
                NeutroniumDismantler.TryDismantle(player, x, y);
            else if (type == PacketType.GrandLibraryBookshelfToggle)
                GrandLibraryWorldSystem.Toggle(player, x, y);
            else
                GrandLibraryWorldSystem.TryBuild(player, x, y);
            return;
        }
        if (size != (type == PacketType.AzureLoongFateChoice ? 2 : 1))
            return;
        Dispatch(Main.player[whoAmI], type, size == 2 ? (AzureLoongFate)reader.ReadByte() : AzureLoongFate.None);
    }

    private static void Dispatch(Player player, PacketType type, AzureLoongFate choice)
    {
        switch (type)
        {
            case PacketType.BlankNotebookSummon:
                GrandLibraryWorldSystem.TrySummonBlankNotebook(player);
                break;
            case PacketType.FirmamentShatterRequest:
            case PacketType.FirmamentTravelRequest:
                ShatteredFirmamentSystem.UsePrism(player, type == PacketType.FirmamentTravelRequest);
                break;
            case PacketType.GrandLibraryClearStructure:
                GrandLibraryWorldSystem.TryClear(player);
                break;
            case PacketType.AzureLoongFateChoice:
                AzureLoongWorldSystem.Choose(player, choice);
                break;
            case PacketType.AzureLoongSparRequest:
                AzureLoongWorldSystem.Spar(player);
                break;
        }
    }
}
