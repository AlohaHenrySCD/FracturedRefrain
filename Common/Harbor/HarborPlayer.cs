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
    internal bool InArcade { get; private set; }
    internal bool Lit { get; private set; }
    internal bool CanLight => HarborSystem.Near(Player, HarborArcade.Door) && Player.HasItem(HarborArcade.FlameType);
    internal byte Region;
    internal bool Sailing;
    internal int Delay;
    private int airborne;
    private const int Flight = 100;
    private const int DoorRange = 6;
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
        InArcade = Lit = Sailing = InHarbor = false;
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

    internal void Sync(int recipient = -1, Vector2? doorFeet = null)
    {
        if (Main.netMode != NetmodeID.Server || !HarborMap.Active)
            return;
        ModPacket packet = HarborPackets.Create(PacketType.HarborVisit);
        packet.Write((byte)Player.whoAmI);
        packet.Write((byte)(Room + 1));
        packet.Write(Region);
        packet.Write((byte)((Sailing ? 1 : 0) | (InHarbor ? 2 : 0) | (doorFeet.HasValue ? 4 : 0) |
            (InArcade ? 8 : 0) | (Lit ? 16 : 0)));
        if (doorFeet is Vector2 feet)
        {
            packet.Write(feet.X);
            packet.Write(feet.Y);
        }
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
        if (Room < 0 && !InArcade && (HarborCity.RoomAt(tile.X, tile.Y) >= 0 || HarborArcade.Protected(tile)))
            return false;
        return !LocalZone || !Sailing && WithinBounds(position);
    }

    private bool LocalZone => InHarbor || InArcade || Room >= 0 || Sailing || HarborMap.InTide(Player.Center);

    private bool WithinBounds(Vector2 position)
    {
        Point tile = position.ToTileCoordinates();
        if (InArcade)
            return HarborArcade.Interior.Contains(tile);
        if (Room >= 0)
            return HarborCity.Interior(Room).Contains(tile);
        var (west, east) = HarborMap.Limits(Region);
        return tile.X >= west && tile.X < east && tile.Y is >= HarborMap.Ceiling and < HarborMap.Floor;
    }

    public override void PostUpdateEquips()
    {
        if (!HarborMap.Active || !LocalZone || InArcade || Room >= 0 || Sailing)
            return;
        Player.wingTimeMax = Math.Min(Player.wingTimeMax, Flight);
        Player.wingTime = Math.Min(Player.wingTime, Math.Max(0, Flight - airborne));
    }

    public override void PreUpdateMovement()
    {
        if (!HarborMap.Active || !LocalZone || Player.dead || Player.ghost || InArcade || Room >= 0 || Sailing)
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
        if (Player.dead || Player.ghost)
        {
            if (InArcade || Lit || Room >= 0 || Sailing || Region != 0)
            {
                ResetVisit();
                Sync();
            }
            return;
        }

        if (transferTicks > 0)
        {
            // The server also forwards old PlayerControls to observers before this hook.
            transferTicks--;
            if (Vector2.DistanceSquared(Player.position, origin) < 480 * 480 &&
                Vector2.DistanceSquared(Player.position, destination) > 480 * 480)
            {
                Player.oldPosition = Player.position = destination;
                Player.velocity = Vector2.Zero;
            }
        }
        Point current = Player.Center.ToTileCoordinates();
        if (Lit && Main.netMode != NetmodeID.MultiplayerClient && !CanLight)
        {
            Lit = false;
            Sync();
        }
        if (!InArcade && Room < 0 && Main.netMode != NetmodeID.MultiplayerClient &&
            (HarborCity.RoomAt(current.X, current.Y) >= 0 || HarborArcade.Protected(current)))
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

        if (InArcade || Room >= 0)
        {
            Rectangle room = InArcade ? HarborArcade.Interior : HarborCity.Interior(Room);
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
        Safe(position, player.width, player.height);

    private static bool Safe(Vector2 position, int width, int height) =>
        !Collision.SolidCollision(position, width, height) &&
        !Collision.AnyHurtingTiles(position, width, height) &&
        !Collision.WetCollision(position, width, height);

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

    private static bool ByDoor(Point door, Vector2 feet)
    {
        Vector2 offset = feet - door.ToWorldCoordinates(8, 0);
        return offset.Y <= 0 && offset.Y % 16 == 0 && offset.LengthSquared() <= DoorRange * DoorRange * 256;
    }

    // Check the hitbox after dismounting, without dismounting on a failed request.
    private bool CanStand(Point door, Vector2 feet)
    {
        if (!ByDoor(door, feet))
            return false;
        Tile floor = Main.tile[(int)(feet.X / 16), (int)(feet.Y / 16)];
        if (!floor.HasUnactuatedTile || floor.IsHalfBlock || floor.Slope != SlopeType.Solid ||
            !(Main.tileSolid[floor.TileType] || Main.tileSolidTop[floor.TileType] && floor.TileFrameY == 0))
            return false;
        int height = Player.mount.Active ? Player.defaultHeight : Player.height;
        Vector2 topLeft = feet - new Vector2(Player.width / 2, height);
        return Safe(topLeft, Player.width, height) && !Collision.LavaCollision(topLeft, Player.width, height);
    }

    private bool FindDoorLanding(Point from, Point to, out Vector2 feet)
    {
        // Keep sub-tile movement. A broken house can also evacuate a player far from its door.
        feet = new Vector2(Player.Bottom.X + (to.X - from.X) * 16, to.Y * 16);
        if (HarborSystem.Near(Player, from) && CanStand(to, feet))
            return true;

        for (int dy = 0; dy <= DoorRange; dy++)
            for (int i = 0; i <= DoorRange * 2; i++)
            {
                int dx = i % 2 == 0 ? i / 2 : -(i + 1) / 2;
                feet = to.ToWorldCoordinates(8 + dx * 16, -dy * 16);
                if (CanStand(to, feet))
                    return true;
            }
        return false;
    }

    internal void Enter(int id)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)id >= HarborMap.Count ||
            Room >= 0 || Sailing || Region != 0)
            return;
        if (!FindDoorLanding(HarborCity.Door(id), HarborCity.Entry(id), out Vector2 feet))
        {
            HarborSystem.Tell(Player, "Blocked");
            return;
        }
        CrossDoor(id, feet);
    }

    internal void UseSocket(HarborAction action)
    {
        // Project the flame from the inventory. No world item to lose or duplicate
        // if the player backs away, dies or disconnects before the second click.
        if (action == HarborAction.Socket)
        {
            Lit = true;
            InHarbor = true;
            Sync();
        }
        else if (Lit)
        {
            if (FindDoorLanding(HarborArcade.Door, HarborArcade.Entry, out Vector2 feet))
                CrossDoor(-1, feet, arcade: true);
            else
                HarborSystem.Tell(Player, "Blocked");
        }
    }

    internal void Leave()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !InArcade && (uint)Room >= HarborMap.Count)
            return;
        Point from = InArcade ? HarborArcade.Entry : HarborCity.Entry(Room);
        Point to = InArcade ? HarborArcade.Door : HarborCity.Door(Room);
        if (FindDoorLanding(from, to, out Vector2 feet))
            CrossDoor(-1, feet);
        else
            Shore(0);
    }

    internal void ReceiveVisit(int room, byte region, byte flags)
    {
        transferTicks = 0;
        Room = room;
        Region = region;
        Sailing = (flags & 1) != 0;
        InHarbor = (flags & 2) != 0;
        InArcade = (flags & 8) != 0;
        Lit = (flags & 16) != 0;
    }

    internal void ReceiveDoor(int room, Vector2 feet, bool arcade)
    {
        if (Player.dead || Player.ghost || Sailing || Region != 0 || (Room >= 0 || InArcade) == (room >= 0 || arcade))
            return;
        // Only the visitor has the destination section. Observers validate the same geometry.
        Point door = arcade ? HarborArcade.Entry : InArcade ? HarborArcade.Door :
            room < 0 ? HarborCity.Door(Room) : HarborCity.Entry(room);
        if (ByDoor(door, feet))
            CrossDoor(room, feet, arcade);
    }

    private void CrossDoor(int room, Vector2 feet, bool arcade = false)
    {
        if (Player.mount.Active)
            Player.mount.Dismount(Player);
        Player.StopVanityActions(multiplayerBroadcast: false);
        Player.pulley = false;
        Player.velocity.Y = 0;
        Vector2 spot = feet - new Vector2(Player.width / 2, Player.height);
        if (Main.netMode == NetmodeID.Server)
            RemoteClient.CheckSection(Player.whoAmI, spot);
        if (Main.netMode != NetmodeID.SinglePlayer)
            RememberTransfer(spot);
        Room = room;
        Lit = false;
        InArcade = arcade;
        InHarbor = true;
        Shift(spot);
        Player.fallStart2 = Player.fallStart;
        Player.ResetAdvancedShadows();
        Array.Fill(Player.shadowPos, spot);
        Sync(doorFeet: feet);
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
        InArcade = Lit = Sailing = false;
        Room = -1;
        Region = destination;
        Sync();
        Move(spot);
    }

    private void RememberTransfer(Vector2 spot)
    {
        transferTicks = 90;
        origin = Player.position;
        destination = spot;
    }

    internal void Move(Vector2 spot, bool wrap = false)
    {
        int id = Player.whoAmI;
        if (Main.netMode == NetmodeID.Server)
        {
            RemoteClient.CheckSection(id, spot);
            RememberTransfer(spot);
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
