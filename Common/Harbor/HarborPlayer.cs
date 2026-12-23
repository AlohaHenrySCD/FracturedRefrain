using System;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.ShamanGrove;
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
    internal bool InNeonArcade { get; private set; }
    internal bool InAnyArcade => InArcade || InNeonArcade;
    internal byte Region;
    internal bool Sailing;
    internal int Delay;
    private int airborne;
    private int? savedRocketTimeMax;
    private const int DoorRange = 6;
    internal bool InHarbor { get; set; }
    private bool pendingArrival = true;
    private int transferTicks;
    private Vector2 origin, destination;

    public override void OnEnterWorld() => BeginVisit();
    public override void PlayerDisconnect()
    {
        Shipyard.Disconnect(Player);
        BeginVisit();
    }

    public override void SetControls()
    {
        if (Main.netMode == NetmodeID.Server || Main.myPlayer != Player.whoAmI)
            return;
        if (Shipyard.Busy)
        {
            Main.playerInventory = false;
            Player.controlInv = Player.controlThrow = Player.controlQuickHeal = Player.controlQuickMana = false;
        }
        if (Shipyard.Busy || Sailing && !HarborShip.Docked)
            Player.controlUseItem = Player.controlUseTile = Player.controlHook = Player.controlMount = false;
    }

    public override bool CanUseItem(Item item) => !Shipyard.Busy && (!Sailing || HarborShip.Docked);
    public override void OnRespawn() => ResetVisit();

    internal void BeginVisit()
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
        RevokeNeon();
        Room = -1;
        Region = 0;
        bool aboard = Sailing;
        InArcade = Lit = Sailing = InHarbor = false;
        if (aboard)
            HarborShip.CheckPilot();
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

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        Sync(toWho);
        if (toWho == -1 && fromWho == Player.whoAmI)
            SteelClock.Send(fromWho);
    }

    internal void Sync(int recipient = -1, Vector2? doorFeet = null)
    {
        if (Main.netMode != NetmodeID.Server || !HarborMap.Active)
            return;
        ModPacket packet = HarborPackets.Create(PacketType.HarborVisit);
        packet.Write((byte)Player.whoAmI);
        packet.Write((byte)(Room + 1));
        packet.Write(Region);
        packet.Write((byte)((Sailing ? 1 : 0) | (InHarbor ? 2 : 0) | (doorFeet.HasValue ? 4 : 0) |
            (InArcade ? 8 : 0) | (Lit ? 16 : 0) | (InNeonArcade ? 32 : 0)));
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
        if (InNeonArcade)
            return Grove.NeonRoom.Contains(tile);
        if (Room < 0 && !InArcade && (HarborRooms.RoomAt(tile.X, tile.Y) >= 0 || HarborArcade.Protected(tile) ||
            Grove.Active && Grove.NeonRoom.Contains(tile)))
            return false;
        return !LocalZone || !Sailing && WithinBounds(position);
    }

    private bool LocalZone => InHarbor || InAnyArcade || Room >= 0 || Sailing || HarborMap.InRegion(Player.Center);

    private bool WithinBounds(Vector2 position)
    {
        Point tile = position.ToTileCoordinates();
        if (InArcade)
            return HarborArcade.Interior.Contains(tile);
        if (Room >= 0)
            return HarborRooms.Interior(Room).Contains(tile);
        var (west, east) = HarborMap.Limits(Region);
        return tile.X >= west && tile.X < east && tile.Y is >= HarborMap.Ceiling and < HarborMap.Floor;
    }

    internal int FlightBudget => HarborMap.FlightLimit(Region);
    private bool Outdoors => HarborMap.Active && LocalZone && !InAnyArcade &&
        Room < 0 && !Sailing && !Player.dead && !Player.ghost;
    internal bool FlightRestricted => Outdoors && Region != SteelMap.Region;
    internal bool FlightExhausted => FlightRestricted && airborne >= FlightBudget;

    public override void ResetEffects()
    {
        // Unlike wings and accessory flags, vanilla initializes this only once.
        if (savedRocketTimeMax is int capacity)
        {
            Player.rocketTimeMax = capacity;
            savedRocketTimeMax = null;
        }
    }

    private void GroundFlight()
    {
        if (Player.mount.Active && !Player.mount.Cart)
            Player.mount.Dismount(Player);
        savedRocketTimeMax ??= Player.rocketTimeMax;
        Player.wingTime = Player.wingTimeMax = Player.wings = Player.wingsLogic = 0;
        Player.rocketTime = Player.rocketTimeMax = Player.rocketBoots = Player.rocketDelay = 0;
        Player.carpet = Player.canCarpet = Player.empressBrooch = false;
        Player.carpetTime = 0;
        Player.carpetFrame = -1;
    }

    public override void PostUpdateEquips()
    {
        if (!FlightRestricted)
        {
            airborne = 0;
            return;
        }
        int budget = FlightBudget;
        int remaining = Math.Max(0, budget - airborne);
        Player.empressBrooch = false;
        Player.wingTimeMax = Math.Min(Player.wingTimeMax, budget);
        Player.wingTime = Math.Min(Player.wingTime, remaining);
        if (remaining == 0)
            GroundFlight();
        else if (Player.carpetTime > remaining)
            Player.carpetTime = remaining;
    }

    private bool OnGround()
    {
        if (Collision.SolidCollision(Player.BottomLeft, Player.width, 3, true))
            return true;

        // SolidCollision only accepts frameY == 0 for solid tops. Styled platforms
        // use frameY for material, including the marble stairs and galleries.
        Point foot = Player.BottomLeft.ToTileCoordinates();
        for (int x = foot.X; x * 16 < Player.Right.X; x++)
        {
            if (!WorldGen.InWorld(x, foot.Y))
                continue;
            Tile tile = Main.tile[x, foot.Y];
            if (tile.HasUnactuatedTile && TileID.Sets.Platforms[tile.TileType])
                return true;
        }
        return false;
    }

    public override void PreUpdateMovement()
    {
        if (Outdoors && Player.position.Y >= HarborMap.Ceiling * 16)
            Player.velocity.Y = Math.Max(Player.velocity.Y, HarborMap.Ceiling * 16 - Player.position.Y);
        if (!FlightRestricted)
        {
            airborne = 0;
            return;
        }
        int budget = FlightBudget;
        bool grounded = Player.velocity.Y >= 0 && OnGround();
        if (grounded || StarTide.Submerged(Player.Bottom - Vector2.UnitY))
            airborne = 0;
        else if (airborne < budget)
            airborne++;
        if (airborne >= budget)
        {
            GroundFlight();
            if (Player.grappling[0] < 0 && !Player.pulley)
                Player.velocity.Y = Math.Max(1.5f, Player.velocity.Y);
        }
    }

    internal void Constrain()
    {
        if (Player.dead || Player.ghost)
        {
            if (InAnyArcade || Lit || Room >= 0 || Sailing || Region != 0)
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
        if (Main.netMode != NetmodeID.MultiplayerClient && HarborSystem.HasSteel &&
            Player.GetModPlayer<SteelPlayer>().CorrectVisit(this, current))
            return;
        if (Lit && Main.netMode != NetmodeID.MultiplayerClient && !CanLight)
        {
            Lit = false;
            Sync();
        }
        if (InNeonArcade)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                (!SkyAiWorldSystem.IsSiteOpen(SkyAiKind.Neon) || !Grove.NeonRoom.Contains(current)))
            {
                // Mirrors and recalls use the world spawn, not the tree's door.
                if (current.Y >= 500)
                    Shore(0);
                else
                    ReturnToGrove();
            }
            return;
        }
        if (!InArcade && Room < 0 && Main.netMode != NetmodeID.MultiplayerClient &&
            (HarborRooms.RoomAt(current.X, current.Y) >= 0 || HarborArcade.Protected(current) ||
             Grove.Active && Grove.NeonRoom.Contains(current)))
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
            Rectangle room = InArcade ? HarborArcade.Interior : HarborRooms.Interior(Room);
            Rectangle box = new(room.X * 16, room.Y * 16, room.Width * 16, room.Height * 16);
            if (!box.Contains(Player.Hitbox))
                Leave();
            return;
        }

        var (west, east) = HarborMap.Limits(Region);
        float x = Player.Center.X / 16;
        // Only the last stretch of open sea repeats; a reversal immediately leads home.
        bool atWest = x < west + 80 || Region == SteelMap.Region && x == west + 80;
        if (atWest || x > east - 80 || Region == SteelMap.Region && x == east - 80)
        {
            int direction = atWest ? 1 : -1;
            float next = x + direction * HarborMap.Current(Region);
            if (next >= west + 80 && next <= east - 80 && Player.position.Y >= HarborMap.Ceiling * 16 &&
                Player.Bottom.Y < HarborMap.Floor * 16)
            {
                Vector2 target = Player.position + new Vector2(direction * HarborMap.Current(Region) * 16, 0);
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
    internal bool FindFloor(Point door, out Vector2 target, int radius = 10, int rise = 12)
    {
        for (int dy = 0; dy <= rise; dy++)
            for (int i = 0; i <= 2 * radius; i++)
            {
                int x = door.X + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
                int y = door.Y - dy;
                Tile tile = Main.tile[x, y];
                if (!tile.HasUnactuatedTile || tile.IsHalfBlock || tile.Slope != SlopeType.Solid ||
                    !(Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType] && tile.TileFrameY == 0))
                    continue;
                target = new Vector2(x * 16 + 8 - Player.width / 2, y * 16 - Player.height);
                if (Safe(target, Player) && !Collision.LavaCollision(target, Player.width, Player.height))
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

        return FindLanding(to, out feet);
    }

    private bool FindLanding(Point to, out Vector2 feet)
    {
        feet = default;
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

    private bool FindNeonLanding(out Vector2 feet)
    {
        foreach (Point spot in Grove.NeonLandings)
            if (FindLanding(spot, out feet))
                return true;
        feet = default;
        return false;
    }

    internal void UseAltar()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Grove.Active || Room != Grove.Secret ||
            Region != Grove.Region || Sailing || InAnyArcade || !HarborSystem.Near(Player, Grove.Altar))
            return;
        if (!HarborSystem.LeafPlaced && !Player.HasItem(ModContent.ItemType<EmeraldLeaf>()))
        {
            HarborSystem.Tell(Player, "LeafSlot");
            return;
        }
        if (!SkyAiWorldSystem.IsSiteOpen(SkyAiKind.Neon) ||
            !SkyAiWorldSystem.IntactCore(SkyAiKind.Neon, Grove.NeonCenter) ||
            !FindNeonLanding(out Vector2 feet))
        {
            HarborSystem.Tell(Player, "Blocked");
            return;
        }
        HarborSystem.PlaceLeaf();
        Room = -1;
        InNeonArcade = InHarbor = true;
        Transfer(feet);
    }

    internal void ReturnToGrove()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !InNeonArcade)
            return;
        if (!Grove.Active || !FindLanding(Grove.Entry(Grove.Secret), out Vector2 feet))
        {
            Shore(Grove.Active ? Grove.Region : (byte)0);
            return;
        }
        RevokeNeon();
        Room = Grove.Secret;
        Transfer(feet);
    }

    private void Transfer(Vector2 feet)
    {
        StopForTransfer();
        Move(feet - new Vector2(Player.width / 2, Player.height));
        Sync();
    }

    // Vanilla TeleportEntity preserves the client's mount and momentum.
    private void StopForTransfer()
    {
        if (Player.mount.Active)
            Player.mount.Dismount(Player);
        Player.pulley = false;
        Player.velocity = Vector2.Zero;
    }

    private void RevokeNeon()
    {
        if (!InNeonArcade)
            return;
        SkyAiEncounterSystem.Leave(Player);
        if (Main.netMode != NetmodeID.Server && Main.myPlayer == Player.whoAmI)
            SkyAiEncounterSystem.AbortLocal();
        InNeonArcade = false;
    }

    internal void Enter(int id)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !HarborRooms.Belongs(id, Region) ||
            Region == SteelMap.Region && !SteelMap.Admits(Player) ||
            Room >= 0 || InAnyArcade || Sailing)
            return;
        if (!FindDoorLanding(HarborRooms.Door(id), HarborRooms.Entry(id), out Vector2 feet))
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
        if (Main.netMode == NetmodeID.MultiplayerClient || !InArcade && !HarborRooms.Belongs(Room, Region))
            return;
        Point from = InArcade ? HarborArcade.Entry : HarborRooms.Entry(Room);
        Point to = InArcade ? HarborArcade.Door : HarborRooms.Door(Room);
        if (FindDoorLanding(from, to, out Vector2 feet))
            CrossDoor(-1, feet);
        else
            Shore(Region);
    }

    internal void ReceiveVisit(int room, byte region, byte flags)
    {
        transferTicks = 0;
        bool neon = (flags & 32) != 0;
        if (neon != InNeonArcade && Player.whoAmI == Main.myPlayer)
            StopForTransfer();
        if (!neon)
            RevokeNeon();
        InNeonArcade = neon;
        Room = room;
        Region = region;
        Sailing = (flags & 1) != 0;
        InHarbor = (flags & 2) != 0;
        InArcade = (flags & 8) != 0;
        Lit = (flags & 16) != 0;
    }

    internal void ReceiveDoor(int room, Vector2 feet, bool arcade)
    {
        if (Player.dead || Player.ghost || Sailing || InNeonArcade ||
            (Room >= 0 || InArcade) == (room >= 0 || arcade) ||
            (InArcade || arcade ? Region != 0 : !HarborRooms.Belongs(room < 0 ? Room : room, Region)))
            return;
        // Only the visitor has the destination section. Observers validate the same geometry.
        Point door = arcade ? HarborArcade.Entry : InArcade ? HarborArcade.Door :
            room < 0 ? HarborRooms.Door(Room) : HarborRooms.Entry(room);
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
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        // On an island every exit is tied to the same six-tile interaction circle.
        Vector2 spot;
        if (destination > 0 && HarborShip.CanTravel(Player, destination) &&
            FindLanding(HarborMap.Landing(destination), out Vector2 feet))
        {
            StopForTransfer();
            spot = feet - new Vector2(Player.width / 2, Player.height);
        }
        else
        {
            destination = 0;
            if (!FindFloor(HarborCity.Berth, out spot) && !FindFloor(HarborCity.Berth, out spot, 64, 32) &&
                !FindFloor(HarborMap.ReturnGate, out spot, 32, 24) &&
                !FindFloor(HarborMap.Arrival, out spot, 32, 24))
            {
                ReleaseToStarSea();
                HarborSystem.ReturnToMain(Player);
                return;
            }
        }
        RevokeNeon();
        bool aboard = Sailing;
        InArcade = Lit = Sailing = false;
        Room = -1;
        Region = destination;
        InHarbor = true;
        pendingArrival = false;
        if (aboard)
            HarborShip.CheckPilot();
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
