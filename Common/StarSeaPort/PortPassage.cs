using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.StarSeaPort.PortRegistry;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortPassage : ModPlayer
{
    private enum Phase : byte { Idle, Opening, Arrived, Cancelled }
    private const int OpenTicks = 14, FadeTicks = 12;
    private const int FrameTicks = 4, ArrivalPeak = 10;
    private const int CloseTick = ArrivalPeak + 3 * FrameTicks;
    // Style 6 skips both Main.TeleportEffect and the player's trailing dust in 1.4.4.
    private const int PassageStyle = TeleportationStyleID.DebugTeleport;
    private Phase phase;
    private Point source;
    private Point destination;
    private int age;

    internal float Blackout => phase switch
    {
        Phase.Opening => MathHelper.Clamp((age - OpenTicks) / (float)FadeTicks, 0, 1),
        Phase.Arrived or Phase.Cancelled => MathHelper.Clamp(1 - age / (float)FadeTicks, 0, 1),
        _ => 0
    };

    public override void Load()
    {
        PacketHandler.Register(PacketType.PortPortalRequest, ReceiveRequest);
        PacketHandler.Register(PacketType.PortPortalEffect, ReceiveEffect);
    }

    public override void OnEnterWorld() => phase = Phase.Idle;
    public override void UpdateDead() => phase = Phase.Idle;

    public override void PreUpdateBuffs()
    {
        // Vanilla has already applied the high-altitude multiplier by this hook.
        if (InHall(Player))
            Player.gravity = Player.defaultGravity;
    }

    public override void SetControls()
    {
        if (phase == Phase.Opening)
        {
            Player.controlLeft = Player.controlRight = Player.controlJump = Player.controlDown = false;
            Player.controlHook = Player.controlMount = false;
        }
    }

    internal static bool Use(Point door)
    {
        if (Main.LocalPlayer.GetModPlayer<PortPassage>().phase != Phase.Idle)
            return false;
        if (!Partner(door, out _))
        {
            if (!FirmamentPort.Active)
                return false;
            PortServices.Request(PortServices.Action.Mark, door);
            return true;
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.LocalPlayer.GetModPlayer<PortPassage>().Start(door);
        else
        {
            ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
            packet.Write((byte)PacketType.PortPortalRequest);
            packet.Write((short)door.X);
            packet.Write((short)door.Y);
            packet.Send();
        }
        return true;
    }

    private static void ReceiveRequest(BinaryReader reader, int who, int size)
    {
        if (Main.netMode != NetmodeID.Server || size != 5 || (uint)who >= Main.maxPlayers ||
            Netplay.Clients[who].State != 10 || !Main.player[who].active)
            return;
        Main.player[who].GetModPlayer<PortPassage>().Start(new Point(reader.ReadInt16(), reader.ReadInt16()));
    }

    private static void ReceiveEffect(BinaryReader reader, int who, int size)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || size != 7)
            return;
        int id = reader.ReadByte();
        Phase next = (Phase)reader.ReadByte();
        Point door = new(reader.ReadInt16(), reader.ReadInt16());
        if (id >= Main.maxPlayers || !Main.player[id].active || next is < Phase.Opening or > Phase.Cancelled ||
            !Partner(door, out Point target))
            return;
        var passage = Main.player[id].GetModPlayer<PortPassage>();
        passage.source = door;
        passage.destination = target;
        passage.Change(next);
    }

    private void Change(Phase next)
    {
        phase = next;
        age = 0;
        if (next == Phase.Arrived)
        {
            Player.velocity = Vector2.Zero;
            Player.fallStart = Player.fallStart2 = (int)(Player.position.Y / 16);
        }
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket effect = Mod.GetPacket();
            effect.Write((byte)PacketType.PortPortalEffect);
            effect.Write((byte)Player.whoAmI);
            effect.Write((byte)phase);
            effect.Write((short)source.X);
            effect.Write((short)source.Y);
            effect.Send();
        }
        else if (next == Phase.Opening)
        {
            SoundEngine.PlaySound(SoundID.DoorOpen with { Volume = 0.6f, Pitch = -0.05f, PitchVariance = 0f },
                source.ToWorldCoordinates(24, 32));
        }
    }

    internal static bool Intact(Point origin)
    {
        int type = ModContent.TileType<PortPortalDoorTile>();
        for (int x = 0; x < 3; x++)
            for (int y = 0; y < 4; y++)
            {
                Tile tile = Main.tile[origin.X + x, origin.Y + y];
                if (!tile.HasUnactuatedTile || tile.TileType != type ||
                    tile.TileFrameX != x * 18 || tile.TileFrameY != y * 18)
                    return false;
            }
        return true;
    }

    internal static bool Usable(Point door) => Intact(door) && WorldGen.SolidTile(door.X + 1, door.Y + 4);

    private bool Ready() => Player.active && !Player.dead && !Player.ghost && !Player.CCed &&
        !Player.mount.Active && Player.grapCount == 0 && Player.WithinRange(source.ToWorldCoordinates(24, 32), 96f)
        && Intact(source) && Intact(destination);

    private void Start(Point door)
    {
        if (phase != Phase.Idle || !Partner(door, out destination))
            return;
        source = door;
        if (Ready())
            Change(Phase.Opening);
    }

    private bool Travel()
    {
        if (!Partner(source, out Point target) || target != destination || !Ready())
            return false;
        Vector2 pos = destination.ToWorldCoordinates(24, 64) - new Vector2(Player.width / 2f, Player.height);
        if (!WorldGen.SolidTile(destination.X + 1, destination.Y + 4) ||
            Collision.SolidCollision(pos, Player.width, Player.height) || Collision.LavaCollision(pos, Player.width, Player.height))
            return false;
        if (Main.netMode == NetmodeID.Server)
            RemoteClient.CheckSection(Player.whoAmI, pos);
        Player.velocity = Vector2.Zero;
        Player.Teleport(pos, PassageStyle);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI,
                pos.X, pos.Y, PassageStyle);
        return true;
    }

    public override void PostUpdate()
    {
        if (phase == Phase.Idle)
            return;
        age++;
        if (phase == Phase.Opening)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && age == OpenTicks + FadeTicks)
                Change(Travel() ? Phase.Arrived : Phase.Cancelled);
            else if (age > 180)
                phase = Phase.Idle;
        }
        else if (phase == Phase.Arrived && age == CloseTick && Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.DoorClosed with { Volume = 0.45f, Pitch = -0.07f, PitchVariance = 0f },
                destination.ToWorldCoordinates(24, 32));
        }
        else if (age >= FadeTicks + OpenTicks)
            phase = Phase.Idle;
    }

    internal static int Frame(Point door)
    {
        int frame = 0;
        foreach (Player player in Main.ActivePlayers)
        {
            var p = player.GetModPlayer<PortPassage>();
            if (p.phase == Phase.Opening && p.source == door)
                frame = Math.Max(frame, Math.Min(3, p.age / FrameTicks));
            if (p.phase == Phase.Arrived && p.destination == door)
                frame = Math.Max(frame, Math.Max(0, 3 - Math.Abs(p.age - ArrivalPeak) / FrameTicks));
            if (p.phase is Phase.Arrived or Phase.Cancelled && p.source == door)
                frame = Math.Max(frame, Math.Max(0, 3 - p.age / FrameTicks));
        }
        return frame;
    }
}
