using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Harbor;

internal enum VoyageStage : byte { Docked, Departing, Crossing, Arriving }

internal static class HarborShip
{
    internal const byte Nobody = byte.MaxValue;
    internal static byte Region { get; private set; }
    internal static byte Pilot { get; private set; } = Nobody;
    internal static bool Occupied => Pilot != Nobody;
    internal static bool Docked => Stage == VoyageStage.Docked;
    internal static int Voyage { get; private set; }
    internal static byte From { get; private set; }
    internal static byte To { get; private set; }
    internal static VoyageStage Stage { get; private set; }
    internal static int Frame { get; private set; }
    internal static int Heading => Stage switch { VoyageStage.Departing => 1, VoyageStage.Arriving => -1, _ => 0 };
    private static int serial, sinceSnapshot;
    private static float display;
    internal static float VisualFrame => Main.netMode == NetmodeID.MultiplayerClient ? display : Frame;
    internal static int Mooring(int region) => 16 * (region switch
    {
        0 => HarborMap.Right + 104,
        Grove.Region => Grove.Pier.X + 26,
        SteelMap.Region => SteelMap.Pier.X + 26,
        _ => HarborMap.Landing(region).X + 110
    });
    internal static int Marker(int region) => (HarborMap.Limits(region).East - 80 - HarborMap.Current(region) / 2) * 16;
    internal static float Waterline => HarborMap.Sea * 16;
    internal static float Thrust => Heading == 0 ? 0 :
        MathHelper.Clamp(((Heading == 1 ? VisualFrame : 90 - VisualFrame) - 15) / 75, 0, 1);
    internal static float Plank => Docked ? 1 : Heading == 0 ? 0 :
        MathHelper.Clamp((Heading == 1 ? 15 - VisualFrame : VisualFrame - 75) / 15, 0, 1);
    internal static float X => MathHelper.Lerp(Mooring(Region), Marker(Region),
        Stage == VoyageStage.Crossing ? 1 : Thrust * Thrust);

    internal static void Reset() => Dock(0);

    private static void Dock(byte region)
    {
        Region = From = To = region;
        Pilot = Nobody;
        Stage = VoyageStage.Docked;
        Frame = Voyage = sinceSnapshot = 0;
        display = 0;
    }

    // Position follows uniquely from the route and phase. No float coordinates on the wire.
    internal static void Write(BinaryWriter writer)
    {
        writer.Write(Region);
        writer.Write(Pilot);
        writer.Write(Voyage);
        writer.Write(From);
        writer.Write(To);
        writer.Write((byte)Stage);
        writer.Write((byte)Frame);
    }

    internal static void Read(BinaryReader reader, bool worldData = false)
    {
        byte region = reader.ReadByte(), pilot = reader.ReadByte();
        int voyage = reader.ReadInt32();
        byte from = reader.ReadByte(), to = reader.ReadByte();
        VoyageStage stage = (VoyageStage)reader.ReadByte();
        int frame = reader.ReadByte();
        int regions = worldData ? SteelMap.Region + 1 : HarborMap.Regions;
        bool crossed = stage == VoyageStage.Arriving || stage == VoyageStage.Crossing && frame >= 90;
        if (from >= regions || to >= regions || region != (crossed ? to : from) ||
            stage > VoyageStage.Arriving || frame >= (stage == VoyageStage.Crossing ? 180 : 90) ||
            (stage == VoyageStage.Docked ? voyage != 0 || from != to || frame != 0 :
                voyage <= 0 || from == to || pilot == Nobody))
            return;
        if (Voyage != voyage || Stage != stage || Region != region || Math.Abs(display - frame) > 20)
            display = frame;
        sinceSnapshot = 0;
        (Region, Pilot, Voyage, From, To, Stage, Frame) = (region, pilot, voyage, from, to, stage, frame);
    }

    private static void Send()
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        var packet = HarborPackets.Create(PacketType.HarborShip);
        Write(packet);
        packet.Send();
    }

    internal static bool CanSail(int from, int to) => (uint)from < HarborMap.Regions &&
        (uint)to < HarborMap.Regions && from != to;

    // Individual admission is checked again at the crossing and at the actual landing.
    internal static bool CanTravel(Player player, int to) =>
        (uint)to < HarborMap.Regions && (to != SteelMap.Region || SteelMap.Admits(player));

    internal static void Handle(HarborPlayer traveler, HarborAction action, byte argument)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || action != HarborAction.Course && argument != 0)
            return;
        Player player = traveler.Player;
        if (traveler.Region == SteelMap.Region && !SteelMap.Admits(player))
        {
            if (action == HarborAction.Ferry && HarborSystem.Near(player, SteelMap.Pier))
                player.GetModPlayer<SteelPlayer>().ResolveCase();
            return;
        }
        if (!traveler.Sailing)
        {
            if (!HarborSystem.Near(player, HarborMap.Landing(traveler.Region)))
                return;
            if (action == HarborAction.Ferry && traveler.Region != 0)
            {
                traveler.Shore(0);
                return;
            }
            if (action != HarborAction.Board || Shipyard.AwaitingApplication)
                return;
            if (!HarborSystem.Built || !HarborSystem.Core || Region != traveler.Region || !Docked)
            {
                HarborSystem.Tell(player, !HarborSystem.Built ? "NeedHull" : !HarborSystem.Core ? "NeedCore" : "Away");
                return;
            }
            if (!Occupied)
                Pilot = (byte)player.whoAmI;
            traveler.Sailing = true;
            Send();
            traveler.Sync();
            traveler.Move(Deck(player));
            return;
        }
        if (!Docked || traveler.Region != Region)
            return;
        if (action == HarborAction.Land)
        {
            traveler.Shore(Region);
            return;
        }
        if (action != HarborAction.Course || player.whoAmI != Pilot || !CanSail(Region, argument) ||
            !CanTravel(player, argument))
            return;
        foreach (Player member in Main.ActivePlayers)
            if (Aboard(member) && !CanTravel(member, argument))
                member.GetModPlayer<HarborPlayer>().Shore(Region);
        Voyage = ++serial;
        From = Region;
        To = argument;
        Stage = VoyageStage.Departing;
        Send();
    }

    private static bool Aboard(Player player) => player.active && !player.dead && !player.ghost &&
        player.GetModPlayer<HarborPlayer>().Sailing &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[player.whoAmI].State == 10);

    internal static void CheckPilot()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Occupied || Aboard(Main.player[Pilot]))
            return;
        foreach (Player player in Main.ActivePlayers)
            if (Aboard(player))
            {
                Pilot = (byte)player.whoAmI;
                Send();
                return;
            }
        // Region changes only at the covered midpoint, so it is also the rollback port.
        Dock(Region);
        Send();
    }

    internal static void Update()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // Predict at most one send interval. Never advance a phase, migrate or settle here.
            if (!Docked)
            {
                int end = Stage == VoyageStage.Crossing ? 179 : 89;
                int estimate = Math.Min(end, Frame + Math.Min(20, ++sinceSnapshot));
                display = MathHelper.Lerp(Math.Min(display + 1, end), estimate, .22f);
            }
            return;
        }
        CheckPilot();
        if (Docked)
            return;

        Frame++;
        if (Stage == VoyageStage.Crossing && Frame == 90)
        {
            foreach (Player member in Main.ActivePlayers)
                if (Aboard(member) && !CanTravel(member, To))
                    member.GetModPlayer<HarborPlayer>().Shore(From);
            if (Docked)
                return;
            Region = To;
            Send();
            foreach (Player player in Main.ActivePlayers)
            {
                if (!Aboard(player))
                    continue;
                var crew = player.GetModPlayer<HarborPlayer>();
                crew.Region = Region;
                crew.Sync();
                crew.Move(Deck(player));
            }
            return;
        }
        if (Frame == (Stage == VoyageStage.Crossing ? 180 : 90))
        {
            if (Stage == VoyageStage.Arriving)
            {
                Dock(To);
                foreach (Player player in Main.ActivePlayers)
                    if (Aboard(player))
                        player.GetModPlayer<HarborPlayer>().Shore(Region);
                HarborSystem.LogVoyage();
            }
            else
            {
                Stage++;
                Frame = 0;
                if (Stage == VoyageStage.Crossing && Main.netMode == NetmodeID.Server)
                    foreach (Player player in Main.ActivePlayers)
                        if (Aboard(player))
                        {
                            RemoteClient.CheckSection(player.whoAmI, new Vector2(Marker(To), Waterline));
                            RemoteClient.CheckSection(player.whoAmI, HarborMap.Landing(To).ToWorldCoordinates());
                        }
            }
        }
        if (Frame % 20 == 0)
            Send();
    }

    private static Vector2 Deck(Player player) => new(X + (player.whoAmI == Pilot ? -38 : 28) - player.width / 2,
        Waterline - 32 - player.height);

    internal static void Carry(HarborPlayer traveler)
    {
        if (!Occupied)
            return;
        Player player = traveler.Player;
        if (player.mount.Active)
            player.mount.Dismount(player);
        player.position = Deck(player);
        player.velocity = Vector2.Zero;
        player.fallStart = player.fallStart2 = (int)player.position.Y / 16;
    }
}
