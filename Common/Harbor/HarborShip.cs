using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

// One shared vessel. It is moored until the helm orders departure, so both players
// can embark, but the pilot can also take a solo trip without moving anyone ashore.
internal static class HarborShip
{
    internal const byte Nobody = byte.MaxValue;
    internal static byte Region { get; private set; }
    internal static byte Pilot { get; private set; } = Nobody;
    internal static bool Occupied => Pilot != Nobody;
    internal static float X { get; private set; }
    internal static int Heading { get; private set; }
    internal static int Mooring(int region) => 16 * (region switch
    {
        0 => HarborMap.Right + 104,
        Grove.Region => Grove.Pier.X + 26,
        _ => HarborMap.Landing(region).X + 110
    });
    // Halfway between the swimmer's wrap points, out of view at both ends.
    internal static int Marker(int region) => (HarborMap.Limits(region).East - 80 - HarborMap.Current(region) / 2) * 16;
    internal static bool AtMarker => X >= Marker(Region);
    internal static bool Docked => X == Mooring(Region) && Heading == 0;
    internal static float Waterline => HarborMap.Sea * 16;
    private static float Speed => (12 + HarborSystem.Hull) * (1 - HarborSystem.Wear * .08f);

    internal static void Reset() => Dock(0);

    private static void Dock(byte region)
    {
        Region = region;
        Pilot = Nobody;
        Heading = 0;
        X = Mooring(region);
    }

    internal static void Write(BinaryWriter writer)
    {
        writer.Write(Region);
        writer.Write(Pilot);
        writer.Write((sbyte)Heading);
        writer.Write(X);
    }

    internal static void Read(BinaryReader reader, bool worldData = false)
    {
        byte region = reader.ReadByte();
        byte pilot = reader.ReadByte();
        int heading = reader.ReadSByte();
        float x = reader.ReadSingle();
        // WorldData sends the layout flags after the ship. Standalone packets
        // can be checked immediately against the loaded world's open routes.
        if (region > Grove.Region || !worldData && region >= HarborMap.Regions ||
            Math.Abs(heading) > 1 || !float.IsFinite(x) || x < Mooring(region) || x > Marker(region))
            return;
        Region = region;
        Pilot = pilot;
        Heading = heading;
        X = x;
    }

    private static void Send()
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = HarborPackets.Create(PacketType.HarborShip);
        Write(packet);
        packet.Send();
    }

    internal static void Handle(HarborPlayer traveler, HarborAction action, byte argument)
    {
        Player player = traveler.Player;
        if (action != HarborAction.Course && argument != 0)
            return;
        if (!traveler.Sailing)
        {
            if (!HarborSystem.Near(player, HarborMap.Landing(traveler.Region)))
                return;
            if (action == HarborAction.Ferry && traveler.Region != 0)
            {
                // The public launch keeps a stranded crew member independent of a recalled ship.
                traveler.Shore(0);
                return;
            }
            if (action != HarborAction.Board)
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

        if (action == HarborAction.Land && Docked)
        {
            traveler.Shore(Region);
            ChoosePilot();
            Send();
            return;
        }
        if (player.whoAmI != Pilot || traveler.Region != Region)
            return;
        if (action == HarborAction.Sail && !AtMarker)
            Heading = 1;
        else if (action == HarborAction.Turn && X > Mooring(Region))
            Heading = -1;
        else if (action == HarborAction.Course && AtMarker && Heading == 0 && argument < HarborMap.Regions && argument != Region)
        {
            Dock(argument);
            foreach (Player member in Main.ActivePlayers)
            {
                HarborPlayer crew = member.GetModPlayer<HarborPlayer>();
                if (crew.Sailing && !member.dead)
                    crew.Shore(argument);
            }
            HarborSystem.LogVoyage();
        }
        else
            return;
        Send();
    }

    private static bool Aboard(Player player) => player.active && !player.dead && !player.ghost &&
        player.GetModPlayer<HarborPlayer>().Sailing &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[player.whoAmI].State == 10);

    private static void ChoosePilot()
    {
        if (Occupied && Aboard(Main.player[Pilot]))
            return;
        foreach (Player player in Main.ActivePlayers)
            if (Aboard(player))
            {
                Pilot = (byte)player.whoAmI;
                return;
            }
        Dock(Region);
    }

    internal static void Update()
    {
        if (!Occupied)
            return;
        if (Main.netMode != NetmodeID.MultiplayerClient && !Aboard(Main.player[Pilot]))
        {
            ChoosePilot();
            Send();
        }
        if (Heading == 0)
            return;
        X = Math.Clamp(X + Heading * Speed, Mooring(Region), Marker(Region));
        if (AtMarker && Heading > 0 || X == Mooring(Region) && Heading < 0)
            Heading = 0;
        if (Heading == 0 || Main.GameUpdateCount % 20 == 0)
            Send();
    }

    private static Vector2 Deck(Player player) => new(X + (player.whoAmI == Pilot ? -38 : 28) - player.width / 2,
        Waterline - 32 - player.height);

    internal static void Carry(HarborPlayer traveler)
    {
        if (!Occupied)
            return;
        Player player = traveler.Player;
        player.position = Deck(player);
        player.velocity = Vector2.Zero;
        player.fallStart = (int)player.position.Y / 16;
        if (player.mount.Active)
            player.mount.Dismount(player);
    }
}
