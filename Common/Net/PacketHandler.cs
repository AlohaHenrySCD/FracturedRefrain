using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.Items.Consumables;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class PacketHandler
{
    private const byte FirstModuleId = 147;
    private static readonly Dictionary<PacketType, Action<BinaryReader, int, int>> Handlers = new();

    // The reader is past the type byte. Check direction and exact size (including type) before reading.
    internal static void Register(PacketType type, Action<BinaryReader, int, int> handler)
    {
        if ((byte)type < FirstModuleId)
            throw new ArgumentOutOfRangeException(nameof(type), "Reserved or frozen packet ID.");
        ArgumentNullException.ThrowIfNull(handler);
        Handlers.Add(type, handler);
    }

    internal static void Clear() => Handlers.Clear();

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

    internal static void SendLucidDragUpdate(byte targetKind, short targetIndex, float cursorX, float cursorY, byte flags)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidDragUpdate);
        packet.Write(targetKind);
        packet.Write(targetIndex);
        packet.Write(cursorX);
        packet.Write(cursorY);
        packet.Write(flags);
        packet.Send();
    }

    internal static void SendLucidEraseProjectiles(float cursorX, float cursorY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidEraseProjectiles);
        packet.Write(cursorX);
        packet.Write(cursorY);
        packet.Send();
    }

    internal static void RequestLucidRealityShutter()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidRealityShutter);
        packet.Send();
    }

    internal static void BroadcastLucidRealityShutter(byte casterWhoAmI)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidRealityShutter);
        packet.Write(casterWhoAmI);
        packet.Send();
    }

    internal static void SendLucidCustomDamagePop(int recipient, float worldX, float worldY, int damage, byte styleFlags)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidCustomDamagePop);
        packet.Write(worldX);
        packet.Write(worldY);
        packet.Write(damage);
        packet.Write(styleFlags);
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
        if (size < 1 || start + size > stream.Length)
            return;

        PacketType type = (PacketType)reader.ReadByte();
        if ((byte)type >= FirstModuleId)
        {
            if (Handlers.TryGetValue(type, out var handler))
                handler(reader, whoAmI, size);
            return;
        }
        if (type == PacketType.TrailState)
        {
            if (size == 32 && Main.netMode == NetmodeID.MultiplayerClient)
                Hardmode.Outings.TrailRoutes.Receive(reader);
            return;
        }
        if (type == PacketType.LibraryReadShelf)
        {
            if (size == 5 && Main.netMode == NetmodeID.Server && Netplay.Clients[whoAmI].State == 10)
                Main.player[whoAmI].GetModPlayer<PrehardmodeCluesPlayer>().ReadShelf(reader.ReadInt16(), reader.ReadInt16());
            return;
        }
        if (type == PacketType.PersonalClueScene)
        {
            if (size == 2 && Main.netMode == NetmodeID.MultiplayerClient)
                Main.LocalPlayer.GetModPlayer<PrehardmodeCluesPlayer>().ReceiveScene((InvestigationClue)reader.ReadByte());
            return;
        }
        if (type is PacketType.RehearsalJoin or PacketType.BellPlace or PacketType.BellBounce)
        {
            RehearsalPackets.Handle(reader, whoAmI, type, size);
            return;
        }
        if (type is PacketType.SilverJugTransfer or PacketType.SilverJugResult)
        {
            SilverJugPlayer.Handle(reader, whoAmI, type, size);
            return;
        }
        if (type is PacketType.RabbitWatchInspect or PacketType.RabbitWatchOpen)
        {
            if (size == 2)
                RabbitWatchSystem.Handle(type, whoAmI, reader.ReadByte());
            return;
        }
        if (type is PacketType.LoongInspect or PacketType.LoongReflection)
        {
            LoongInvestigationSystem.Handle(reader, whoAmI, type, size);
            return;
        }
        if (type == PacketType.RefitGrant)
        {
            if (size == 6 && Main.netMode == NetmodeID.MultiplayerClient)
                Hardmode.Foundry.Grimm.Grant(reader.ReadByte(), reader.ReadInt16(), reader.ReadInt16());
            return;
        }
        if (type == PacketType.ExpeditionRequest)
        {
            if (size == 7 && Main.netMode == NetmodeID.Server && Netplay.Clients[whoAmI].State == 10)
                Hardmode.Expedition.Handle(Main.player[whoAmI], (Hardmode.ExpeditionAction)reader.ReadByte(),
                    reader.ReadByte(), reader.ReadInt16(), reader.ReadInt16());
            return;
        }
        if (type == PacketType.UnderworldTransit)
        {
            if (size == 2 && Main.netMode == NetmodeID.Server && Netplay.Clients[whoAmI].State == 10)
                Hardmode.UnderworldTransit.Use(Main.player[whoAmI], reader.ReadByte());
            return;
        }
        if (type is PacketType.GroveTalk or PacketType.GroveResult or PacketType.GroveLoad)
        {
            GrovePackets.Handle(reader, whoAmI, type, size);
            return;
        }
        if (type is PacketType.HarborRequest or PacketType.HarborVisit or
            PacketType.HarborShip or PacketType.HarborExit or PacketType.HarborCurrent)
        {
            HarborPackets.Handle(reader, whoAmI, type, size);
            return;
        }
        if (type is PacketType.LucidBossBar or PacketType.LucidPage or PacketType.LucidMetaResult or PacketType.LucidRetake)
        {
            LucidMetaPackets.Handle(reader, whoAmI, type, size);
            return;
        }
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
            else if (size == 1 && type == PacketType.FirmamentExit)
                ShatteredFirmamentSystem.Exit();
            else if (size == 1 && type == PacketType.MidnightTrain)
                Main.LocalPlayer.GetModPlayer<MidnightTrainPlayer>().ReceiveTicket();
            else if (size == 2 && type == PacketType.LucidRealityShutter)
            {
                byte casterWhoAmI = reader.ReadByte();
                LucidSnapshotPlayer.OnClientReceiveRealityShutter(casterWhoAmI);
            }
            else if (size == 14 && type == PacketType.LucidCustomDamagePop)
            {
                float worldX = reader.ReadSingle();
                float worldY = reader.ReadSingle();
                int damage = reader.ReadInt32();
                byte styleFlags = reader.ReadByte();
                if (float.IsFinite(worldX) && float.IsFinite(worldY) && damage > 0 && styleFlags <= 3)
                {
                    bool isReality = (styleFlags & 1) != 0;
                    bool isCrit = (styleFlags & 2) != 0;
                    LucidRealityVisualSystem.SpawnDamageNumber(new(worldX, worldY), damage, isReality, isCrit);
                }
            }
            return;
        }

        if (type is PacketType.LucidDragUpdate or PacketType.LucidEraseProjectiles or PacketType.LucidRealityShutter)
        {
            if (Main.netMode != NetmodeID.Server || Netplay.Clients[whoAmI].State != 10)
                return;
        }
        if (type == PacketType.LucidDragUpdate)
        {
            if (size != 13)
                return;
            byte targetKind = reader.ReadByte();
            short targetIndex = reader.ReadInt16();
            float cursorX = reader.ReadSingle();
            float cursorY = reader.ReadSingle();
            byte flags = reader.ReadByte();
            if (targetKind == 0 ? targetIndex != -1 || flags > LucidSnapshotPlayer.CancelDragFlag : flags != 0)
                return;
            LucidSnapshotPlayer.HandleDragUpdatePacket(Main.player[whoAmI], targetKind, targetIndex, cursorX, cursorY, flags);
            return;
        }
        if (type == PacketType.LucidEraseProjectiles)
        {
            if (size != 9)
                return;
            float cursorX = reader.ReadSingle();
            float cursorY = reader.ReadSingle();
            LucidSnapshotPlayer.HandleEraseProjectilesPacket(Main.player[whoAmI], cursorX, cursorY);
            return;
        }
        if (type == PacketType.LucidRealityShutter)
        {
            if (size != 1)
                return;
            LucidSnapshotPlayer.TriggerRealityShutterServer(Main.player[whoAmI]);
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
            case PacketType.ClockworkRabbitSummon:
                LateInvitation.TrySummon(player);
                break;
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
