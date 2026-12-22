using System;
using FracturedRefrain.Common.Net;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

public sealed class HarborPlayer : ModPlayer
{
    internal int Room = -1;
    internal byte Region;
    internal bool Sailing;
    internal int Delay;
    private int airborne;
    private const int Flight = 100;
    internal bool InHarbor { get; set; }
    private bool pendingArrival = true;
    private int transferTicks;
    private Vector2 origin, destination;

    public override void OnEnterWorld() => BeginVisit();
    public override void PlayerDisconnect() => BeginVisit();
    public override void OnRespawn() => ResetVisit();

    private void BeginVisit()
    {
        ResetVisit();
        pendingArrival = true;
    }

    // Beds and moved world spawns can override the coast. Correct only the initial arrival.
    internal void Arrive()
    {
        if (!pendingArrival || Player.dead || Player.ghost || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        pendingArrival = false;
        if (HarborSystem.Near(Player, HarborMap.Arrival, 2))
            return;
        if (FindFloor(HarborMap.Arrival, out Vector2 spot) || FindFloor(HarborMap.ReturnGate, out spot))
            Move(spot);
        else
            Shore(0);
    }

    private void ResetVisit()
    {
        Room = -1;
        Region = 0;
        Sailing = InHarbor = false;
        Delay = airborne = transferTicks = 0;
    }

    // Other Star Sea destinations call this before their own authoritative transfer.
    // A raw position update (including a client teleport) cannot leave the current.
    internal void ReleaseToStarSea()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        pendingArrival = false;
        ResetVisit();
        Sync();
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer) => Sync(toWho);

    internal void Sync(int recipient = -1)
    {
        if (Main.netMode != NetmodeID.Server || !HarborMap.Active)
            return;
        ModPacket packet = HarborPackets.Create(PacketType.HarborVisit);
        packet.Write((byte)Player.whoAmI);
        packet.Write((byte)(Room + 1));
        packet.Write(Region);
        packet.Write((byte)((Sailing ? 1 : 0) | (InHarbor ? 2 : 0)));
        packet.Send(recipient);
    }

    public override void PostUpdate()
    {
        if (Delay > 0)
            Delay--;
        if (InHarbor && !HarborMap.Active)
            ResetVisit();
    }

    public override bool CanBeTeleportedTo(Vector2 position, string context)
    {
        if (!HarborMap.Active)
            return true;
        Point tile = position.ToTileCoordinates();
        if (Room < 0 && HarborCity.RoomAt(tile.X, tile.Y) >= 0)
            return false;
        return !LocalZone || !Sailing && WithinBounds(position);
    }

    private bool LocalZone => InHarbor || Room >= 0 || Sailing || HarborMap.InTide(Player.Center);

    private bool WithinBounds(Vector2 position)
    {
        Point tile = position.ToTileCoordinates();
        if (Room >= 0)
            return HarborCity.Interior(Room).Contains(tile);
        var (west, east) = HarborMap.Limits(Region);
        return tile.X >= west && tile.X < east && tile.Y is >= HarborMap.Ceiling and < HarborMap.Floor;
    }

    public override void PostUpdateEquips()
    {
        if (!HarborMap.Active || !LocalZone || Room >= 0 || Sailing)
            return;
        Player.wingTimeMax = Math.Min(Player.wingTimeMax, Flight);
        Player.wingTime = Math.Min(Player.wingTime, Math.Max(0, Flight - airborne));
    }

    public override void PreUpdateMovement()
    {
        if (!HarborMap.Active || !LocalZone || Player.dead || Player.ghost || Room >= 0 || Sailing)
            return;
        bool grounded = Player.velocity.Y >= 0 && Collision.SolidCollision(Player.BottomLeft, Player.width, 3, true);
        if (grounded || StarTide.Submerged(Player.Bottom - Vector2.UnitY))
            airborne = 0;
        else if (airborne < Flight)
            airborne++;
        if (airborne >= Flight)
        {
            Player.wingTime = Player.rocketTime = 0;
            if (Player.mount.Active && !Player.mount.Cart)
                Player.mount.Dismount(Player);
            if (Player.grappling[0] < 0 && !Player.pulley)
                Player.velocity.Y = Math.Max(1.5f, Player.velocity.Y);
        }
        if (Player.position.Y >= HarborMap.Ceiling * 16)
            Player.velocity.Y = Math.Max(Player.velocity.Y, HarborMap.Ceiling * 16 - Player.position.Y);
    }

    internal void Constrain()
    {
        if (Player.dead)
        {
            if (Room >= 0 || Sailing || Region != 0)
            {
                ResetVisit();
                Sync();
            }
            return;
        }

        if (Main.netMode == NetmodeID.Server && transferTicks > 0)
        {
            // Input sent just before a teleport still carries its old position. It must
            // not look like the player escaped from the new room on the first tick.
            transferTicks--;
            if (Vector2.DistanceSquared(Player.position, origin) < 480 * 480 &&
                Vector2.DistanceSquared(Player.position, destination) > 480 * 480)
            {
                Player.position = destination;
                Player.velocity = Vector2.Zero;
            }
        }
        Point current = Player.Center.ToTileCoordinates();
        if (Room < 0 && Main.netMode != NetmodeID.MultiplayerClient && HarborCity.RoomAt(current.X, current.Y) >= 0)
        {
            // A bed, mirror or another mod can place someone in an unregistered interior.
            Shore(0);
            return;
        }
        if (!LocalZone)
            return;
        InHarbor = true;
        if (Sailing)
        {
            HarborShip.Carry(this);
            return;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (Room >= 0)
        {
            Rectangle room = HarborCity.Interior(Room);
            Rectangle box = new(room.X * 16, room.Y * 16, room.Width * 16, room.Height * 16);
            if (!box.Contains(Player.Hitbox))
                Leave();
            return;
        }

        var (west, east) = HarborMap.Limits(Region);
        float x = Player.Center.X / 16;
        // Only the last stretch of open sea repeats; a reversal immediately leads home.
        if (x < west + 80 || x > east - 80)
        {
            int direction = x < west + 80 ? 1 : -1;
            float next = x + direction * HarborMap.Loop;
            if (next >= west + 80 && next <= east - 80 && Player.position.Y >= HarborMap.Ceiling * 16 &&
                Player.Bottom.Y < HarborMap.Floor * 16)
            {
                Vector2 target = Player.position + new Vector2(direction * HarborMap.Loop * 16, 0);
                // The floor can rise between matching waves. Keep a diver in the
                // current rather than dropping them on the city pier.
                while (target.Y > HarborMap.Sea * 16 - Player.height && !Safe(target, Player))
                    target.Y -= 16;
                if (Safe(target, Player))
                {
                    Move(target, wrap: true);
                    return;
                }
            }
        }
        else if (Player.position.Y >= HarborMap.Ceiling * 16 && Player.Bottom.Y < HarborMap.Floor * 16)
            return;
        else if (Player.position.Y < HarborMap.Ceiling * 16)
        {
            Vector2 top = new(Player.position.X, HarborMap.Ceiling * 16);
            if (Safe(top, Player))
            {
                Move(top);
                return;
            }
        }
        Shore(Region);
    }

    internal static bool Safe(Vector2 position, Player player) =>
        !Collision.SolidCollision(position, player.width, player.height) &&
        !Collision.AnyHurtingTiles(position, player.width, player.height) &&
        !Collision.WetCollision(position, player.width, player.height);

    // Search from the original door outwards; never remove a player's build for a landing.
    internal bool FindFloor(Point door, out Vector2 target)
    {
        for (int dy = 0; dy <= 12; dy++)
            for (int i = 0; i <= 20; i++)
            {
                int x = door.X + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
                int y = door.Y - dy;
                Tile tile = Main.tile[x, y];
                if (!tile.HasUnactuatedTile || !(Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                    continue;
                target = new Vector2(x * 16 + 8 - Player.width / 2, y * 16 - Player.height);
                if (Safe(target, Player))
                    return true;
            }
        target = default;
        return false;
    }

    internal void Enter(int id)
    {
        if (!FindFloor(HarborCity.Entry(id), out Vector2 spot))
        {
            HarborSystem.Tell(Player, "Blocked");
            return;
        }
        Room = id;
        Sync();
        Move(spot);
    }

    internal void Leave()
    {
        if (FindFloor(HarborCity.Door(Room), out Vector2 spot))
        {
            Room = -1;
            Sync();
            Move(spot);
        }
        else
            Shore(0);
    }

    internal void Shore(byte destination)
    {
        if (!FindFloor(HarborMap.Landing(destination), out Vector2 spot))
        {
            // A sealed quay must not strand anyone in an invalidated interior.
            int x = destination == 0 ? HarborMap.UpperShore : HarborMap.Landing(destination).X + 72;
            spot = new Vector2(x * 16, HarborMap.Sea * 16 - Player.height);
            while (!Safe(spot, Player) && spot.Y > (HarborMap.Ceiling + 2) * 16)
                spot.Y -= 16;
            if (!Safe(spot, Player))
            {
                HarborSystem.Tell(Player, "Blocked");
                return;
            }
        }
        Sailing = false;
        Room = -1;
        Region = destination;
        Sync();
        Move(spot);
    }

    internal void Move(Vector2 spot, bool wrap = false)
    {
        int id = Player.whoAmI;
        if (Main.netMode == NetmodeID.Server)
        {
            RemoteClient.CheckSection(id, spot);
            transferTicks = 90;
            origin = Player.position;
            destination = spot;
        }
        if (wrap)
        {
            Shift(spot);
            if (Main.netMode == NetmodeID.Server)
            {
                ModPacket packet = HarborPackets.Create(PacketType.HarborCurrent);
                packet.Write((byte)id);
                packet.Write(spot.X);
                packet.Write(spot.Y);
                packet.Send();
            }
            return;
        }
        Player.velocity = Vector2.Zero;
        if (Player.mount.Active)
            Player.mount.Dismount(Player);
        Player.Teleport(spot, TeleportationStyleID.RodOfDiscord);
        Player.fallStart = (int)spot.Y / 16;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, id, spot.X, spot.Y, TeleportationStyleID.RodOfDiscord);
    }

    // Player.Teleport blacks out long jumps and adds discord particles. At the
    // repeating sea boundary the camera and player must move by exactly the same delta.
    internal void Shift(Vector2 spot)
    {
        Vector2 delta = spot - Player.position;
        Player.RemoveAllGrapplingHooks();
        Player.position = spot;
        Player.oldPosition = spot;
        Player.fallStart = (int)spot.Y / 16;
        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
        {
            Main.screenPosition += delta;
            Main.screenLastPosition += delta;
            Main.renderNow = true;
        }
    }
}
