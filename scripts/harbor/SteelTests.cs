using System.Buffers.Binary;
using System.Reflection;
using FracturedRefrain.Content.Items.SteelShudder.Tools;
using FracturedRefrain.Content.Tiles.SteelShudder;
using Terraria.DataStructures;
using System.Linq;
using System.Collections.Generic;
using FracturedRefrain.Content.Items.SteelShudder;
using FracturedRefrain.Content.Buffs.SteelShudder;
using FracturedRefrain.Content.Mounts.SteelShudder;
using FracturedRefrain.Content.NPCs.SteelShudder;
using FracturedRefrain.Content.Projectiles.SteelShudder;
using Terraria.ModLoader;
using System;
using System.IO;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

internal static class SteelTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    internal static void Run(HarborSystem system, TagCompound generated, HarborPlayer a, HarborPlayer b,
        Func<Vector2, int, int, Vector2> walk, Action<byte> voyage)
    {
        Check(generated.GetInt("HarborVersion") == 6 && generated.GetBool("SteelShudder") &&
            generated.GetInt("SteelLayout") == 1 && generated.ContainsKey("SteelClock"), "Steel keys");
        // A v6 file with a grove predates the city. Preserve the actual terrain on load.
        var old = new TagCompound { ["HarborVersion"] = 6, ["ShamanGrove"] = true };
        Tile sample = Main.tile[1682, 1044];
        sample.TileColor = PaintID.RedPaint;
        foreach (int layout in new[] { 0, 2 })
        {
            if (layout > 0)
            {
                old["SteelShudder"] = true;
                old["SteelLayout"] = layout;
            }
            system.ClearWorld();
            system.LoadWorldData(old);
            Check(!HarborSystem.HasSteel && HarborMap.Regions == 4 && HarborRooms.Count == 20 &&
                !HarborShip.CanSail(0, 4) && !HarborShip.CanTravel(a.Player, 4) &&
                HarborRooms.RoomAt(288, 235) == -1 && !HarborMap.InRegion(SteelMap.Pier.ToWorldCoordinates()) &&
                Main.tile[1682, 1044].TileColor == PaintID.RedPaint, "Old grove remains unchanged");
        }
        sample.TileColor = PaintID.None;
        system.ClearWorld();
        system.LoadWorldData(generated);
        Check(HarborMap.Limits(4) == (1344, 2368) && HarborMap.Current(4) == 96 && HarborMap.Count == 14 &&
            HarborMap.Landing(4) == new Point(2150, 1044) && HarborShip.Mooring(4) == 2176 * 16 &&
            HarborShip.Marker(4) == 2240 * 16 && HarborShip.CanSail(0, 4), "Steel geography");
        Point[] nodes = [new(112, 219), new(160, 122), new(255, 319), new(398, 219), new(350, 122)];
        for (int i = 0; i < 5; i++)
        {
            Check(HarborInterface.Node(i) == nodes[i], $"Chart node {i}");
            for (int j = 0; j < i; j++)
                Check(!HarborInterface.NodeBounds(i).Intersects(HarborInterface.NodeBounds(j)), $"Chart overlaid {i},{j}");
        }
        for (int x = 1344; x < 2368; x++)
        {
            Check(WorldGen.SolidTile(x, HarborMap.Surface(x)) && Main.tile[x, 1179].HasTile, $"Steel shore {x}");
            Check(HarborMap.InTide(new(x * 16, 1052 * 16)) == (x < 1576 || x >= 2136), $"Steel tide {x}");
            if (x is >= 1576 and < 2159)
                Check(WorldGen.SolidTile(x, 1044) &&
                    !Collision.SolidCollision(new Vector2(x * 16, 1044 * 16 - 42), 16, 42), $"Street clearance {x}");
        }
        foreach (int dir in new[] { -1, 1 })
        {
            int start = dir == 1 ? 1892 : 2059;
            Vector2 feet = walk(new(start * 16 + 8, 1044 * 16), dir, Math.Abs(1958 - start) * 16 / 3);
            Check(Math.Abs(feet.X - 1958 * 16 - 8) < 4 && feet.Y == 1008 * 16, $"Walk to 22 from {start}, {feet}");
            Vector2 below = walk(new((1976 - dir * 72) * 16 + 8, 1044 * 16), dir, 760);
            Check(below.Y == 1044 * 16 && (below.X / 16 - 1976) * dir > 68, "Pass under bridge");
        }
        var guard = new SteelGuard();
        var groveGuard = new GroveGuard();
        var wallGuard = new GroveWallGuard();
        bool damage = false;
        foreach (var (start, end, y) in new[] { (1632, 1816, 1020), (1896, 2056, 1008) })
            for (int x = start; x < end; x++)
                Check(Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Platforms &&
                    !guard.CanKillTile(x, y, TileID.Platforms, ref damage), $"Reserved platform {x}");
        Check(!guard.CanPlace(2150, 1042, TileID.Stone), "Protected pier");
        voyage(4);
        Check(StarTideBackdrop.Period == 96 * 16 && StarTide.Submerged(new(2176 * 16, 1051 * 16)), "City ocean");
        a.Player.wingTimeMax = 400;
        a.Player.wingTime = 400;
        a.Player.position.Y = 610 * 16;
        a.Player.velocity.Y = -8;
        a.PostUpdateEquips();
        a.PreUpdateMovement();
        Check(!a.FlightRestricted && a.Player.wingTimeMax == 400 && a.Player.velocity.Y == 0 &&
            !a.CanBeTeleportedTo(new(1900 * 16, 609 * 16), "test"), "Free flight below Y610");
        a.Player.position.Y -= 16;
        a.Constrain();
        Check(a.Player.position.Y == 610 * 16, "Steel ceiling correction");
        foreach (var (from, to) in new[] { (1424, 1520), (2288, 2192), (1423, 1519), (2289, 2193) })
        {
            a.Player.Center = new(from * 16, 1054 * 16);
            a.Constrain();
            Check(a.Player.Center == new Vector2(to * 16, 1054 * 16) &&
                HarborMap.Surface(from) == HarborMap.Surface(to), "96 tile current");
        }
        int[] doors = [2092, 2026, 1958, 1880, 1812, 1748, 1682, 1614];
        int[] widths = [40, 52, 48, 42, 46, 48, 42, 40];
        Main.BlackFadeIn = 0;
        for (byte id = 20; id <= 27; id++)
        {
            int i = id - 20, cx = 288 + 244 * i;
            Point door = HarborRooms.Door(id), entry = HarborRooms.Entry(id);
            Rectangle room = HarborRooms.Interior(id);
            Check(door == new Point(doors[i], id == 22 ? 1008 : 1044) && entry == new Point(cx, 235) &&
                room == new Rectangle(cx - widths[i] / 2 - 5, 194, widths[i] + 10, 46) &&
                HiddenArcadeView.Hidden(cx, 235) && !Grove.Sanctuary(entry) &&
                !room.Intersects(SkyAiLayout.Protection(HarborArcade.Center)) && !room.Intersects(Grove.NeonRoom) &&
                HarborRooms.Belongs(id, 4) && !HarborRooms.Belongs(id, 3), $"Registration {id}");
            Check(groveGuard.CanKillTile(cx, 235, 0, ref damage) && wallGuard.CanExplode(cx, 235, 0),
                $"Grove guards ignore city room {id}");
            for (int other = 0; other < id; other++)
                Check(!room.Intersects(HarborRooms.Interior(other)), $"Room overlap {id},{other}");
            int furniture = 0;
            for (int x = room.Left; x < room.Right; x++)
            for (int y = room.Top; y < room.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (!SteelRooms.Hall(id).Contains(x, y))
                    Check(WorldGen.SolidTile(x, y) && Main.tileBlockLight[tile.TileType] &&
                        !guard.CanKillTile(x, y, tile.TileType, ref damage), $"Protected shell {id}");
                else if (tile.HasTile && TileObjectData.GetTileData(tile) != null && TileObjectData.IsTopLeft(x, y))
                    furniture++;
            }
            Check(furniture >= 3 && !guard.CanPlace(door.X, door.Y - 2, TileID.Stone) &&
                !guard.CanPlace(cx, 233, TileID.Stone), $"Furniture or threshold {id}");
            Vector2 street = door.ToWorldCoordinates(13, 0);
            a.Player.Bottom = street;
            Main.screenPosition = street - new Vector2(503, 302);
            a.Delay = 0;
            HarborSystem.Handle(a.Player, HarborAction.Door, id);
            Check(a.Room == id && a.Player.Bottom == entry.ToWorldCoordinates(13, 0) &&
                a.Player.Bottom - Main.screenPosition == new Vector2(503, 302), $"Enter and pan {id}");
            byte next = (byte)(id == 27 ? 20 : id + 1);
            b.Player.Bottom = HarborRooms.Door(next).ToWorldCoordinates(8, 0);
            b.Delay = 0;
            HarborSystem.Handle(b.Player, HarborAction.Door, next);
            Check(b.Room == next && !a.CanBeTeleportedTo(b.Player.position, "test") &&
                !b.CanBeTeleportedTo(a.Player.position, "test"), "Two separate visitors");
            a.Delay = 0;
            HarborSystem.Handle(a.Player, HarborAction.LeaveRoom, id);
            Check(a.Room == -1 && b.Room == next && a.Player.Bottom == street &&
                street - Main.screenPosition == new Vector2(503, 302), $"Independent exit {id}");
            b.Leave();
            Main.netMode = NetmodeID.MultiplayerClient;
            void DoorPacket(int target, byte region, Vector2 feet)
            {
                byte[] data = [0, (byte)(target + 1), region, 6, .. BitConverter.GetBytes(feet.X), .. BitConverter.GetBytes(feet.Y)];
                HarborPackets.Handle(new BinaryReader(new MemoryStream(data)), 256, PacketType.HarborVisit, 13);
            }
            DoorPacket(id, Grove.Region, entry.ToWorldCoordinates(8, 0));
            DoorPacket(Grove.Secret, 4, entry.ToWorldCoordinates(8, 0));
            Check(a.Room == -1, "Cross-region city visit");
            DoorPacket(id, 4, entry.ToWorldCoordinates(8, 0));
            Check(a.Room == id && a.Player.Bottom == entry.ToWorldCoordinates(8, 0), "City visit snapshot");
            DoorPacket(-1, 4, street);
            Check(a.Room == -1 && a.Player.Bottom == street, "City return snapshot");
            Main.netMode = NetmodeID.SinglePlayer;
        }
        SteelPreview.Verify();
        using var bytes = new MemoryStream();
        system.NetSend(new BinaryWriter(bytes));
        system.ClearWorld();
        bytes.Position = 0;
        system.NetReceive(new BinaryReader(bytes));
        Check(HarborShip.Region == 4 && HarborSystem.HasSteel && bytes.Position == bytes.Length, "Joining at city");
        byte[] absent = bytes.ToArray();
        absent[2] &= 0x7f; // Clear only the steel flag in the room mask.
        system.NetReceive(new BinaryReader(new MemoryStream(absent)));
        Check(HarborShip.Region == 0 && HarborMap.Regions == 4, "Recheck route after decoding layout");
        bytes.Position = 0;
        system.NetReceive(new BinaryReader(bytes));
        a.Shore(4);
        b.Shore(4);
        voyage(0);
        Console.WriteLine("PASS  Steel old saves, geometry, five ports, crossings, flight, circulation, stairs, 8 interiors, guards and multiplayer camera masks");
    }

    internal static void Packets()
    {
        var clock = new SteelClock();
        clock.Load();
        var time = (Main.time, Main.dayTime, Main.raining);
        static int Peak(int start, float tracks = 0)
        {
            int peak = 0;
            for (int i = start; i < start + 16; i++)
                peak = Math.Max(peak, Math.Abs(SteelScene.Tremor(i, tracks)));
            return peak;
        }
        Check(SteelScene.TrainX(256) == SteelScene.TrainX(2056) && Peak(250) > 0 &&
            Peak(1000) == 0 && Peak(1000, 1) > 0, "Train and track vibration");
        SteelClock.Reset(53999);
        clock.PostUpdateEverything();
        Check(SteelClock.Tick == 54000, "Steel dusk boundary");
        var system = new HarborSystem();
        var save = new TagCompound();
        system.SaveWorldData(save);
        SteelClock.Reset(86399);
        clock.PostUpdateEverything();
        Check(SteelClock.Tick == 0 && time == (Main.time, Main.dayTime, Main.raining), "Clock rollover and global isolation");
        system.LoadWorldData(save);
        Check(SteelClock.Tick == 54000, "Saved city time");
        using var payload = new MemoryStream();
        SteelClock.Write(new BinaryWriter(payload));
        Check(payload.Length == 5 && payload.GetBuffer()[0] == 151 && BitConverter.ToInt32(payload.GetBuffer(), 1) == 54000,
            "Clock wire format");
        static void Receive(int tick, int size = 5, int available = 5, int sender = 256)
        {
            byte[] bytes = [(byte)(4 + size), 0, 250, 0, 151, .. BitConverter.GetBytes(tick), 77];
            using var frame = new MemoryStream(bytes, 0, available + 4);
            frame.Position = 4;
            PacketHandler.Handle(new BinaryReader(frame), Main.netMode == NetmodeID.Server ? 0 : sender);
        }
        Main.netMode = NetmodeID.Server;
        var inbox = (GroveTests.Inbox)Netplay.Clients[1].Socket;
        inbox.Frames.Clear();
        Netplay.Clients[1].State = 10;
        Main.player[1].GetModPlayer<HarborPlayer>().SyncPlayer(-1, 1, false);
        Check(inbox.Frames.Exists(f => f.Length == 9 && f[4] == 151 && BitConverter.ToInt32(f, 5) == 54000),
            "Clock join snapshot");
        Netplay.Clients[1].State = 1;
        Receive(888);
        Main.netMode = NetmodeID.MultiplayerClient;
        Receive(777, sender: 0);
        Receive(123, 4);
        Receive(456, 6, 6);
        Receive(111, 5, 4);
        Receive(-1);
        Receive(86400);
        Check(SteelClock.Tick == 54000, "Reject reverse, short, long and invalid clock packets");
        Receive(86399, 5, 6);
        clock.PostUpdateEverything();
        Check(SteelClock.Tick == 86399 && SteelClock.Display == 0, "Display interpolation without advancing authority");
        Receive(101);
        Check(SteelClock.Display == 101, "Clock resync");
        Main.netMode = NetmodeID.SinglePlayer;
        CityLife();
        Photos();
        DeviceReset();
        Assets();
        Console.WriteLine("PASS  SteelClock authority, save, 151 packet, direction, frame limits, field range and resync");
    }

    private static Item BindItem(ModItem mod)
    {
        var item = new Item { type = ItemID.Wood, stack = 1 };
        typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(mod, item);
        typeof(Item).GetProperty("ModItem").SetValue(item, mod);
        mod.SetDefaults();
        return item;
    }

    private static NPC BindNpc(ModNPC mod, int slot)
    {
        var npc = new NPC { active = true, type = NPCID.BlueSlime, whoAmI = slot };
        Main.npc[slot] = npc;
        typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(mod, npc);
        typeof(NPC).GetProperty("ModNPC").SetValue(npc, mod);
        mod.SetDefaults();
        npc.life = npc.lifeMax;
        return npc;
    }

    private static Projectile BindShot(ModProjectile mod, int type)
    {
        var q = new Projectile { active = true, type = type, damage = 20, velocity = Vector2.UnitX * 8 };
        typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(mod, q);
        typeof(Projectile).GetProperty("ModProjectile").SetValue(q, mod);
        ContentInstance.Register(mod);
        mod.SetDefaults();
        return q;
    }

    private static void Inventory(NPC resident)
    {
        SteelRound[] rounds = [new HolyRound(), new DarkRound(), new FireRound(), new WaterRound(),
            new IceRound(), new LightningRound(), new ExplosiveRound()];
        CityAmmo[] ammo = [new HolyBullet(), new DarkBullet(), new FireBullet(), new WaterBullet(),
            new IceBullet(), new LightningBullet(), new ExplosiveBullet()];
        int[] damage = [21, 23, 22, 20, 21, 20, 22];
        int[] materials = [ItemID.PixieDust, ItemID.SoulofNight, ItemID.HellstoneBar, ItemID.BottledWater,
            ItemID.IceBlock, ItemID.Wire, ItemID.ExplosivePowder];
        for (int i = 0; i < 7; i++)
        {
            Projectile shot = BindShot(rounds[i], ProjectileID.Bullet + i);
            Item cartridge = BindItem(ammo[i]);
            Check(cartridge.damage == damage[i] && cartridge.ammo == AmmoID.Bullet && cartridge.shoot == shot.type &&
                cartridge.consumable && shot.usesLocalNPCImmunity && shot.penetrate == (i == 3 ? 3 : 1) &&
                shot.ArmorPenetration == (i == 1 ? 12 : 0) && rounds[i].CanHitNPC(resident) == false &&
                SteelFlight.Straight(shot), "Ammo " + ammo[i].Name);
            Check(ammo[i].RecipeSpec == (100, ItemID.MusketBall, 1, materials[i], TileID.HeavyWorkBench), "Recipe ingredient " + i);
        }
        var burst = new RoundBurst();
        Projectile secondary = BindShot(burst, ProjectileID.Bullet);
        Check(!SteelFlight.Straight(secondary) && burst.CanHitNPC(resident) == false, "Secondary damage cannot report");
        var bullet = new Projectile { type = ProjectileID.Bullet, friendly = true, damage = 12, velocity = Vector2.UnitX * 10 };
        Check(SteelFlight.Straight(bullet), "Vanilla bullet");
        bullet.minion = true;
        Check(!SteelFlight.Straight(bullet), "Minion");
        bullet.minion = false;
        bullet.sentry = true;
        Check(!SteelFlight.Straight(bullet), "Sentry");
        bullet.sentry = false;
        bullet.DamageType = DamageClass.Summon;
        Check(!SteelFlight.Straight(bullet), "Summon");
        bullet.DamageType = DamageClass.Ranged;
        foreach (int id in new[] { ProjectileID.ChlorophyteBullet, ProjectileID.Bomb, ProjectileID.CrystalShard })
        {
            bullet.type = id;
            Check(!SteelFlight.Straight(bullet), "Homing, explosive or fragment");
        }
        CityFood[] snacks = [new MangoPomelo(), new DoubleSkinMilk(), new LemonTea(), new SoyMilk(),
            new ShrimpRoll(), new CurryFishBalls(), new RoastGooseRice(), new MidnightChowFun()];
        foreach (CityFood food in snacks)
        {
            Item item = BindItem(food);
            bool special = food is MidnightChowFun;
            Check(item.consumable && item.healLife == 0 && item.healMana == 0 &&
                item.buffType == (special ? BuffID.WellFed3 : 0) && item.buffTime == (special ? 14400 : 0), food.Name);
        }
    }

    private static void Vehicles(Player player)
    {
        ModBuff[] buffs = [new SmartMechanicalArmBuff(), new SharedBikeBuff(), new FoldingScooterBuff()];
        ModMount[] mounts = [new SmartMechanicalArmMount(), new SharedBikeMount(), new FoldingScooterMount()];
        for (int i = 0; i < mounts.Length; i++)
        {
            typeof(ModBuff).GetProperty("Type").SetValue(buffs[i], 100 + i);
            ContentInstance.Register(buffs[i]);
            var data = new Mount.MountData();
            typeof(ModType<Mount.MountData, ModMount>).GetProperty("Entity").SetValue(mounts[i], data);
            mounts[i].SetStaticDefaults();
            Check(data.buff == 100 + i && data.totalFrames == 4 && data.textureWidth == 80 &&
                data.textureHeight == 176 && data.playerYOffsets.Length == data.totalFrames &&
                data.flightTimeMax == 0 && data.runSpeed == new[] { 8, 11, 15 }[i], "Vehicle data " + i);
        }
        var before = (player.blockRange, player.tileSpeed, player.wallSpeed, player.autoJump, player.stepSpeed);
        mounts[0].UpdateEffects(player);
        Check(player.blockRange == before.blockRange + 5 && player.tileSpeed == before.tileSpeed + .5f &&
            player.wallSpeed == before.wallSpeed + .5f, "Engineering arm placement");
        (player.blockRange, player.tileSpeed, player.wallSpeed, player.autoJump, player.stepSpeed) = before;
        Check(mounts[1].MountData.acceleration > mounts[2].MountData.acceleration, "Bike braking and scooter inertia");
    }

    private static void Swings(Player p, NPC npc, SteelAttack hit)
    {
        var swing = new SteelSwing();
        var state = p.GetModPlayer<SteelPlayer>();
        Vector2 screen = Main.screenPosition;
        Main.screenPosition = npc.Center - Main.MouseScreen;
        Item sword = p.HeldItem;
        Rectangle box = npc.Hitbox;
        bool disabled = false;
        foreach (int type in new[] { ItemID.IronPickaxe, ItemID.IronAxe, ItemID.IronHammer })
        {
            p.inventory[0] = new Item(type);
            swing.UseAnimation(p.HeldItem, p);
            swing.UseItemHitbox(p.HeldItem, p, ref box, ref disabled);
            Check(state.Swing == null && !SteelAttack.Using(p), "No tool intent " + type);
            Main.netMode = NetmodeID.Server;
            Check(!hit.TryStrike(p) && !state.SteelBanned, "Reject server tool hit " + type);
            Main.netMode = NetmodeID.SinglePlayer;
        }
        p.inventory[0] = sword;
        Main.screenPosition += Vector2.UnitX * 64;
        swing.UseAnimation(sword, p);
        Main.screenPosition -= Vector2.UnitX * 64;
        swing.UseItemHitbox(sword, p, ref box, ref disabled);
        Check(state.Swing == null && !state.SteelBanned, "Crossing the cursor after swing start is harmless");
        swing.UseAnimation(sword, p);
        Check(state.Swing?.Hit == hit, "Swing locks the initial cursor and serial");
        npc.ai[3]++;
        swing.UseItemHitbox(sword, p, ref box, ref disabled);
        npc.ai[3]--;
        box.Offset(100, 0);
        swing.UseItemHitbox(sword, p, ref box, ref disabled);
        Check(!state.SteelBanned && state.Swing?.Hit == hit, "Slot reuse and a missed hitbox do not strike");
        Main.screenPosition += Vector2.UnitX * 64;
        box = npc.Hitbox;
        var connection = Netplay.Connection;
        var wire = new GroveTests.Inbox();
        Netplay.Connection = new RemoteServer { Socket = wire, State = 10 };
        typeof(ModNet).GetMethod("SetModNetDiagnosticsUI", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, [Array.Empty<Mod>()]);
        Main.netMode = NetmodeID.MultiplayerClient;
        swing.UseItemHitbox(sword, p, ref box, ref disabled);
        Main.screenPosition -= Vector2.UnitX * 64;
        swing.UseItemHitbox(sword, p, ref box, ref disabled);
        Check(state.Swing == null && wire.Frames.Single(f => f[2] == 250)[4..].SequenceEqual(Bytes(hit.Write)),
            "One report for the locked resident even after the cursor moves");
        Main.netMode = NetmodeID.SinglePlayer;
        Netplay.Connection = connection;
        Main.screenPosition = screen;
    }

    private static void Flight(Player player, NPC npc, SteelAttack intent)
    {
        player.inventory[0] = new Item(ItemID.Musket);
        var oldScreen = Main.screenPosition;
        Main.screenPosition = npc.Center - Main.MouseScreen;
        var source = new Terraria.DataStructures.EntitySource_ItemUse_WithAmmo(player, player.HeldItem, ItemID.MusketBall);
        var q = new Projectile
        {
            type = ProjectileID.Bullet, active = true, damage = 25, friendly = true, identity = 42, owner = player.whoAmI,
            Center = player.Center, velocity = -Vector2.UnitX * 8
        };
        var shot = new SteelFlight();
        var attack = intent with { Identity = q.identity };
        static byte[] Data(SteelFlight flight, Projectile projectile)
        {
            var bits = new BitWriter();
            using var payload = new MemoryStream();
            flight.SendExtraAI(projectile, bits, new BinaryWriter(payload));
            using var frame = new MemoryStream();
            bits.Flush(new BinaryWriter(frame));
            payload.WriteTo(frame);
            return frame.ToArray();
        }
        shot.OnSpawn(q, source);
        Check(Data(shot, q).Length == 2, "Item-like passive source without Shoot ignored");
        var swing = new SteelSwing();
        swing.Shoot(player.HeldItem, player, source, player.Center, q.velocity, q.type, q.damage, 0);
        shot.OnSpawn(q, source);
        byte[] bytes = Data(shot, q);
        Check(bytes.Length == 22, "Direct primary binds projectile and intent");
        Main.netMode = NetmodeID.Server;
        var remote = new SteelFlight();
        using var reader = new BinaryReader(new MemoryStream(bytes));
        remote.ReceiveExtraAI(q, new BitReader(reader), reader);
        Check(!remote.Confirm(q, player, npc, attack), "Reject report before contact");
        q.Center = npc.Center;
        q.owner = 1;
        Check(!remote.Confirm(q, player, npc, attack), "Wrong owner");
        q.owner = player.whoAmI;
        Check(remote.Confirm(q, player, npc, attack) && !remote.Confirm(q, player, npc, attack), "Direct shot exactly once");
        q.velocity = Vector2.UnitY * 8;
        shot.PostAI(q);
        q.velocity = -Vector2.UnitX * 8;
        Check(!shot.Confirm(q, player, npc, attack), "Guidance invalidates straight trajectory");

        var fast = new SteelFlight();
        q.Center = player.Center;
        q.width = q.height = 4;
        q.velocity = -Vector2.UnitX * 40;
        using var fastData = new BinaryReader(new MemoryStream(bytes));
        fast.ReceiveExtraAI(q, new BitReader(fastData), fastData);
        Check(fast.Confirm(q, player, npc, attack), "Spawn and hit packets before the first server movement");
        var resident = (SteelResident)npc.ModNPC;
        var state = player.GetModPlayer<SteelPlayer>();
        resident.Remember(Main.GameUpdateCount);
        npc.position.X -= 36;
        SteelFlight WallHit(float travel)
        {
            var flight = new SteelFlight();
            q.active = true;
            q.Center = player.Center;
            q.velocity = -Vector2.UnitX * 48;
            using var data = new BinaryReader(new MemoryStream(bytes));
            flight.ReceiveExtraAI(q, new BitReader(data), data);
            Vector2 old = q.velocity;
            q.velocity = -Vector2.UnitX * travel;
            flight.OnTileCollide(q, old);
            q.Center += q.velocity;
            q.velocity = Vector2.Zero;
            flight.PreKill(q, 60);
            q.active = false;
            return flight;
        }
        Check(!WallHit(8).Recent, "Wall clips the segment before the resident");
        var expired = WallHit(44);
        Check(expired.Recent, "Historical aim and contact before impact");
        var tick = typeof(Main).GetField("_gameUpdateCount", BindingFlags.Static | BindingFlags.NonPublic);
        uint now = Main.GameUpdateCount;
        tick.SetValue(null, now + SteelResident.Window);
        state.PostUpdate();
        Check(!expired.Recent && !state.Contacts.ContainsKey(q.identity) && !WallHit(44).Recent,
            "Both snapshots and dead projectiles expire");
        tick.SetValue(null, now);
        var wall = WallHit(44);
        npc.ai[3]++;
        Check(!attack.TryStrike(player), "Inactive projectile cannot hit a replacement resident");
        npc.ai[3]--;
        Check(wall.Recent && !q.active && attack.TryStrike(player) && !attack.TryStrike(player) &&
            npc.life < npc.lifeMax && state.CaseId > 0, "Moving resident and instant wall kill confirm once");
        npc.Center = intent.Aim;
        npc.life = npc.lifeMax;
        state.ClearCase();
        state.SteelBanned = false;
        Main.netMode = NetmodeID.SinglePlayer;
        Main.screenPosition = oldScreen;
        player.inventory[0] = new Item(ItemID.IronBroadsword);
    }

    private static void NativeStrikes(SteelNetwork network, NPC npc)
    {
        Main.netMode = NetmodeID.Server;
        bool Blocked(byte[] payload, int sender = 0, int trim = 0)
        {
            byte type = MessageID.DamageNPC;
            var reader = new BinaryReader(new MemoryStream([(byte)(5 + payload.Length - trim), 0, type,
                (byte)npc.whoAmI, 0, .. payload, 77, 78]));
            reader.BaseStream.Position = 3;
            bool result = network.HijackGetData(ref type, ref reader, sender);
            Check(reader.BaseStream.Position == 3, "Restore native strike cursor");
            return result;
        }
        byte[] valid = Bytes(w =>
        {
            w.Write7BitEncodedInt(300);
            w.Write7BitEncodedInt(500);
            w.Write7BitEncodedInt(DamageClass.Melee.Type);
            w.Write((sbyte)-1);
            w.Write(2f);
            w.Write((byte)7);
        });
        Check(!Blocked(valid) && Blocked(valid, 1), "Only case owner can strike a unit");
        for (int i = 1; i <= valid.Length; i++)
            Check(Blocked(valid, trim: i), "Never borrow bytes past strike boundary " + i);
        byte[] tail = valid[^6..];
        Check(Blocked([.. valid, 0]) && Blocked([0, 1, 0, .. tail]) && Blocked([1, 0, 0, .. tail]) &&
            Blocked([1, 1, (byte)DamageClassLoader.DamageClassCount, .. tail]) &&
            Blocked([128, 128, 128, 128, 8, 1, 0, .. tail]) && Blocked([129, 0, 1, 0, .. tail]) &&
            Blocked([1, 1, 0, 2, .. tail[1..]]) && Blocked([.. valid[..^1], 8]), "Bounded native strike fields");
        foreach (float value in new[] { float.NaN, float.PositiveInfinity, -1f })
            Check(Blocked([.. valid[..^5], .. BitConverter.GetBytes(value), 0]), "Reject invalid knockback");
        Main.netMode = NetmodeID.SinglePlayer;
    }

    private static void Shields(Player victim, Player teammate, SteelUnit unit, SteelOrdnance shell)
    {
        victim.defendedByPaladin = teammate.hasPaladinShield = true;
        victim.team = teammate.team = 1;
        teammate.statLife = teammate.statLifeMax2 = 400;
        teammate.immune = false;
        var vanilla = typeof(Player).GetMethod("ApplyVanillaHurtEffectModifiers",
            BindingFlags.NonPublic | BindingFlags.Instance).CreateDelegate<On_Player.orig_ApplyVanillaHurtEffectModifiers>();
        for (int kind = 0; kind < 3; kind++)
        {
            var reason = PlayerDeathReason.ByNPC(kind == 0 ? unit.NPC.whoAmI : 90);
            if (kind == 1)
            {
                reason.SourceNPCIndex = -1;
                reason.SourceProjectileLocalIndex = 55;
                reason.SourceProjectileType = shell.Projectile.type;
            }
            var modifiers = new Player.HurtModifiers { DamageSource = reason };
            if (kind == 0) unit.ModifyHitPlayer(victim, ref modifiers);
            if (kind == 1) shell.ModifyHitPlayer(victim, ref modifiers);
            SteelPlayer.ApplyProtection(vanilla, victim, ref modifiers);
            Check(modifiers.ToHurtInfo(120, 0, 0, 0, false).Damage == (kind == 2 ? 90 : 120) &&
                victim.defendedByPaladin, "Vanilla shield reduction scoped to ordinary damage");
            var received = PlayerDeathReason.FromReader(new BinaryReader(new MemoryStream(Bytes(reason.WriteSelfTo))));
            Main.myPlayer = teammate.whoAmI;
            bool shared = false;
            SteelPlayer.ShareDamage((target, _) => shared = target.defendedByPaladin && Main.LocalPlayer.hasPaladinShield,
                victim, new Player.HurtInfo { DamageSource = received });
            Check(shared == (kind == 2) && victim.defendedByPaladin && teammate.hasPaladinShield,
                "Remote shield transfer respects serialized enforcement marker");
            Main.myPlayer = victim.whoAmI;
        }
        victim.defendedByPaladin = teammate.hasPaladinShield = false;
        victim.team = teammate.team = 0;
    }

    private static void CityLife()
    {
        var a = Main.player[0].GetModPlayer<HarborPlayer>();
        var b = Main.player[1].GetModPlayer<HarborPlayer>();
        var first = a.Player.GetModPlayer<SteelPlayer>();
        var second = b.Player.GetModPlayer<SteelPlayer>();
        Main.myPlayer = 0;
        a.Shore(4);
        b.Shore(4);
        SteelResident[] people = [new EntryClerk(), new MallClerk(), new CameraClerk(), new ArmyDealer(), new RepairTech(),
            new StationAgent(), new DessertAuntie(), new WokChef(), new OfficeWorker(), new CourierRider(), new SecurityGuard()];
        foreach (SteelResident r in people)
        {
            NPC npc = BindNpc(r, 30 + r.Id);
            npc.ai[3] = SteelLawSystem.NextId();
            var (left, right, floor) = SteelResident.Route(r.Id);
            npc.Bottom = new Vector2((left + right + 1) * 8, floor * 16);
            a.Room = r.Room;
            b.Room = r.Room < 0 ? 20 : -1;
            a.Player.Bottom = b.Player.Bottom = npc.Bottom;
            r.AI();
            Check(r.CanTalk(a.Player) && !r.SameSpace(b.Player) && npc.friendly && npc.dontTakeDamage &&
                npc.dontTakeDamageFromHostiles && !npc.chaseable && npc.npcSlots == 0 && npc.velocity.X != 0 &&
                r.CanBeHitByProjectile(new Projectile()) == false, "Peaceful patrol " + r.Id);
            typeof(Player).GetProperty("talkNPC").SetValue(a.Player, npc.whoAmI);
            r.AI();
            Check(npc.velocity == Vector2.Zero, "Talking stops patrol");
            typeof(Player).GetProperty("talkNPC").SetValue(a.Player, -1);
        }
        Player p = a.Player;
        p.wings = 1;
        p.numMinions = 1;
        Check(SteelResident.Topic(p, 0) == "Flight", "Wing priority");
        p.wings = 0;
        p.controlJump = false;
        Check(SteelResident.Topic(p, 0) == "Robot", "Robot");
        p.armor[10] = BindItem(new StreetCap());
        p.armor[11] = BindItem(new StreetJacket());
        p.armor[12] = BindItem(new StreetJeans());
        Check(SteelResident.Topic(p, 0) == "Local" && SteelResident.Topic(p, 1) == "Evacuate", "Outfit priority");
        for (int slot = 10; slot <= 12; slot++) p.armor[slot] = new Item();
        p.numMinions = 0;
        NPC chef = people[7].NPC;
        Inventory(chef);
        Vehicles(p);
        a.Room = b.Room = 27;
        p.Bottom = chef.Bottom + Vector2.UnitX * 32;
        b.Player.Bottom = chef.Bottom;
        Item noodles = BindItem(new MidnightChowFun());
        foreach (int tick in new[] { 53999, 54000, 86399, 0 })
        {
            SteelClock.Reset(tick);
            Check(first.CanBuyItem(chef, [], noodles) == (tick >= 54000), "Night shelf at " + tick);
        }
        first.Advance(a);
        Check(first.Warned && !first.SteelBanned, "First ticket without a case");
        p.direction = -1;
        p.selectedItem = 0;
        p.inventory[0] = new Item(ItemID.IronBroadsword);
        p.controlUseItem = true;
        p.itemAnimation = 14;
        var hit = new SteelAttack((byte)chef.whoAmI, 28, 0, people[7].Serial, -1, chef.Center);
        Swings(p, chef, hit);
        Flight(p, chef, hit);
        var network = new SteelNetwork();
        network.Load();
        static byte[] Encode(Action<BinaryWriter> write)
        {
            using var ms = new MemoryStream();
            write(new BinaryWriter(ms));
            return ms.ToArray();
        }
        static void Receive(int sender, params byte[] data)
        {
            using var ms = new MemoryStream([(byte)(4 + data.Length), 0, 250, 0, .. data]);
            ms.Position = 4;
            PacketHandler.Handle(new BinaryReader(ms), sender);
        }
        byte[] request = Encode(hit.Write);
        Check(request.Length == 20 && request[0] == 150 &&
            SteelAttack.Read(new BinaryReader(new MemoryStream(request[1..]))) == hit, "150 codec");
        Main.netMode = NetmodeID.MultiplayerClient;
        Receive(256, request);
        Receive(256, 148, 3);
        Receive(0, 149, 0, 3, 1, 1, 0, 0, 0);
        Receive(256, 149, 0, 3, 1, 0, 0, 0, 0);
        Receive(256, 149, 0, 3, 4, 1, 0, 0, 0);
        Receive(256, 149, 0, 3, 1, 1, 0, 0);
        Receive(256, 149, 0, 3, 1, 1, 0, 0, 0, 0);
        Main.netMode = NetmodeID.Server;
        Receive(0, 149, 0, 3, 1, 1, 0, 0, 0);
        Receive(0, 148, 4);
        Receive(0, 148);
        Receive(0, 148, 3, 0);
        Receive(0, request[..^1]);
        Receive(0, [.. request, 0]);
        foreach (SteelAttack invalid in new[] { hit with { Room = 0 }, hit with { Hand = 1 }, hit with { Serial = 0 },
            hit with { Identity = 1 }, hit with { Slot = 255 }, hit with { Aim = new(float.NaN, 2) } })
            Receive(0, Encode(invalid.Write));
        Netplay.Clients[0].State = 1;
        Receive(0, request);
        Netplay.Clients[0].State = 10;
        Check(!first.SteelBanned && first.CaseId == 0 && chef.life == chef.lifeMax, "Malformed or reverse requests");
        byte damageNpc = MessageID.DamageNPC;
        foreach (byte slot in new byte[] { (byte)chef.whoAmI, 90 })
        {
            var input = new BinaryReader(new MemoryStream([5, 0, damageNpc, slot, 0]));
            input.BaseStream.Position = 3;
            Check(network.HijackGetData(ref damageNpc, ref input, 0) == (slot == chef.whoAmI) &&
                input.BaseStream.Position == 3, "Native dispatch restores cursor");
        }
        people[7].Remember(Main.GameUpdateCount);
        chef.position.X -= 24;
        Receive(0, request);
        chef.Center = hit.Aim;
        Check(first.Stage == 1 && first.CaseId > 0 && first.SteelBanned && chef.life < chef.lifeMax &&
            !people[7].CanServe(p) && people[7].CanServe(b.Player), "Explicit melee damage opens one case");
        var status = Encode(w => SteelNetwork.WriteStatus(w, first));
        var profile = Encode(w => SteelNetwork.WriteProfile(w, first));
        Check(profile.SequenceEqual(new byte[] { 148, 3 }) && status.Length == 8 && status[0] == 149, "148/149 codecs");
        Receive(0, 148, 0);
        Check(first.SteelBanned, "Cannot revoke ban");
        int id = first.CaseId;
        first.ClearCase();
        Main.netMode = NetmodeID.MultiplayerClient;
        Receive(256, status);
        Check(first.CaseId == id && first.Stage == 1, "Personal join snapshot");
        Main.netMode = NetmodeID.SinglePlayer;
        first.Age = 118;
        first.Advance(a);
        Check(a.Room == 27, "Shelter delay");
        first.Advance(a);
        Check(a.Room == -1 && HarborSystem.Near(p, SteelRooms.Door(27)) && b.Room == 27, "Individual evacuation");
        a.Enter(27);
        Check(a.Room == -1 && first.Stage == 1, "No evasion through doors");
        b.Leave();
        b.Player.Center = p.Center;
        second.Warned = true;
        var law = new SteelLawSystem();
        foreach (int age in new[] { 1199, 1200, 2999, 3000 })
        {
            first.Age = age - 1;
            first.Advance(a);
            Check(first.Stage == (age < 1200 ? 1 : age < 3000 ? 2 : 3), "Response at " + age);
        }
        first.Age = 3010;
        law.PostUpdatePlayers();
        Check(SteelLawSystem.Alert == 3 && SteelScene.Tremor(250) == 0 && SteelView.Tracks(3, 149) == 0 &&
            SteelView.Tracks(3, 150) > 0 && SteelView.Tracks(2, 155) == 0, "Metro silence then tank tracks");
        var unit = new BattleTank();
        NPC tank = BindNpc(unit, 47);
        tank.ai[0] = p.whoAmI;
        tank.ai[1] = id;
        var shell = new SteelShell();
        Projectile projectile = BindShot(shell, ProjectileID.DeathLaser);
        projectile.ai[0] = p.whoAmI;
        projectile.ai[1] = id;
        int cooldown = 0;
        Check(unit.CanHitPlayer(p, ref cooldown) && !unit.CanHitPlayer(b.Player, ref cooldown) &&
            shell.CanHitPlayer(p) && !shell.CanHitPlayer(b.Player) && unit.CanBeHitByItem(b.Player, new Item()) == false &&
            unit.CanBeHitByProjectile(new Projectile { owner = 1, minion = true }) == false &&
            !tank.chaseable && tank.value == 0 && second.CaseId == 0, "Personal law enforcement");
        NativeStrikes(network, tank);
        Shields(p, b.Player, unit, shell);
        Check(SteelUnit.Rounds.Select(raw => (int)(raw * 2 * Terraria.DataStructures.GameModeData.MasterMode.EnemyDamageMultiplier)).SequenceEqual(new[] { 150, 204, 204, 390, 252 }), "Master damage");
        int mode = Main.GameMode;
        Main.GameMode = GameModeID.Master;
        unit.ApplyDifficultyAndPlayerScaling(2, 2, 2);
        Check(tank.damage == 276 && tank.lifeMax == 37500, "Master contact and health");
        Main.GameMode = mode;
        var tag = new TagCompound();
        first.SaveData(tag);
        var restored = new SteelPlayer();
        restored.LoadData(tag);
        Check(restored.SteelBanned && restored.Warned && restored.CaseId == 0, "Rejoin permanent record");
        byte ship = HarborShip.Region;
        p.Center = new Vector2(1576 * 16, 1042 * 16);
        a.Constrain();
        Check(a.Region == 0 && first.CaseId == 0 && !shell.CanHitPlayer(p) && !HarborShip.CanTravel(p, 4) &&
            HarborShip.CanTravel(b.Player, 4) && HarborShip.Region == ship, "Escape west, shared ship untouched");
        a.Shore(4);
        Check(a.Region == 0, "Arrival denied");
        second.OpenCase();
        b.Player.dead = true;
        second.UpdateDead();
        b.OnRespawn();
        Check(second.ReturnPending && second.CaseId == 0, "Death before bed spawn");
        b.Player.dead = false;
        b.Player.Center = SteelRooms.Door(26).ToWorldCoordinates();
        b.Constrain();
        Check(!second.ReturnPending && b.Region == 0 && !HarborShip.CanTravel(b.Player, 4), "Bed override and ban");
        law.PostUpdatePlayers();
        Check(SteelLawSystem.Alert == 0, "Lift emergency");
        Main.netMode = NetmodeID.Server;
        first.PlayerDisconnect();
        Receive(0, profile);
        Check(first.SteelBanned && first.Warned && first.CaseId == 0, "Profile restores ban without a live case");
        first.PlayerDisconnect();
        second.PlayerDisconnect();
        Main.netMode = NetmodeID.SinglePlayer;
        // New characters in the same slots start independent cases and take different exits.
        a.Shore(4);
        b.Shore(4);
        a.Player.Bottom = b.Player.Bottom = SteelRooms.Door(25).ToWorldCoordinates(8, 0);
        first.OpenCase();
        second.OpenCase();
        Check(first.CaseId != second.CaseId && !shell.CanHitPlayer(p), "No reuse of a previous case");
        first.Age = 1202;
        first.Stage = 2;
        second.Age = 200;
        law.PostUpdatePlayers();
        Check(SteelLawSystem.Alert == 2 && second.Stage == 1, "Highest stage across independent cases");
        a.Player.Center = new Vector2(2136 * 16, 1042 * 16);
        a.Constrain();
        law.PostUpdatePlayers();
        Check(a.Region == 0 && b.Region == 4 && SteelLawSystem.Alert == 1, "East escape leaves second case active");
        SteelPlayer.Spawn((_, _) => { }, b.Player, PlayerSpawnContext.SpawningIntoWorld);
        Check(second.CaseId != 0, "Ordinary spawn does not resolve a case");
        Main.netMode = NetmodeID.Server;
        SteelPlayer.Spawn((player, _) => player.Bottom = SteelRooms.Door(26).ToWorldCoordinates(8, 0),
            b.Player, PlayerSpawnContext.RecallFromItem);
        Check(b.Region == 0 && second.CaseId == 0 && second.SteelBanned && HarborShip.Region == ship,
            "Recall to an in-city bed returns the offender after native spawn");
        Main.netMode = NetmodeID.SinglePlayer;
        law.PostUpdatePlayers();
        Main.netMode = NetmodeID.Server;
        first.PlayerDisconnect();
        second.PlayerDisconnect();
        Main.netMode = NetmodeID.SinglePlayer;
        p.controlUseItem = false;
        p.itemAnimation = 0;
        p.inventory[0] = new Item();
        foreach (SteelResident r in people) r.NPC.active = false;
        tank.active = false;
        Netplay.Clients[1].State = 1;
        Console.WriteLine("PASS  Steel residents, food, ammo, 148-150, explicit harm, isolation, escalation, evacuation, death and ban");
    }
    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        write(new BinaryWriter(stream));
        return stream.ToArray();
    }

    private static void Photos()
    {
        foreach (var (w, h, iw, ih) in new[] { (1920, 1080, 96, 54), (800, 600, 72, 54), (2100, 900, 96, 41),
            (540, 960, 30, 54), (1, 1, 54, 54), (2, 1, 96, 48), (1, 200, 1, 54) })
        {
            var raw = new Color[w * h];
            Array.Fill(raw, Color.White);
            byte[] data = PhotoCodec.Encode(raw, w, h);
            var rgb = PhotoCodec.Decode(data);
            Rectangle inner = new((96 - iw) / 2, (54 - ih) / 2, iw, ih);
            Check(data.Length == 10368 && rgb.Length == 5184 &&
                rgb.Select((c, i) => c == (inner.Contains(i % 96, i / 96) ? Color.White : Color.Black)).All(b => b),
                $"Photo margins {w}x{h}");
        }
        var scene = Enumerable.Range(0, 5184).Select(i => new Color(i % 256, i / 16 % 256, 255 - i % 256)).ToArray();
        scene[0] = Color.Red;
        scene[1] = Color.Lime;
        scene[2] = Color.Blue;
        byte[] pixels = PhotoCodec.Encode(scene, 96, 54);
        Check(pixels.Take(6).SequenceEqual(new byte[] { 0, 248, 224, 7, 31, 0 }) &&
            PhotoCodec.Encode(PhotoCodec.Decode(pixels), 96, 54).SequenceEqual(pixels), "Little-endian RGB565 round trip");

        for (ulong i = 1; i <= 32; i++)
            Check(PhotoTextureCache.Reserve(i) == (int)i - 1, "First 32 texture slots");
        PhotoTextureCache.BeginDraw();
        Check(PhotoTextureCache.Reserve(33) == 0, "Reuse least recently used texture");
        PhotoTextureCache.Clear();
        for (ulong i = 1; i <= 128; i++)
            Check(PhotoTextureCache.Reserve(i) == (int)i - 1, "Do not evict a queued picture");
        Check(PhotoTextureCache.Reserve(129) < 0, "Bound the texture pool");
        PhotoTextureCache.Clear();

        var camera = new SteelCamera();
        Item gear = BindItem(camera);
        gear.type = ItemID.Binoculars;
        ContentInstance.Register(camera);
        camera.Load();
        var shop = new NPCShop(NPCID.Merchant);
        CameraClerk.CameraStock(shop);
        Check(new CameraClerk().Room == 22 && shop.ActiveEntries.Single().Item.type == gear.type, "Camera shelf");
        camera.Unload();
        Check(CameraClerk.CameraStock == null, "Release camera shelf");
        var template = new PhotoPrint();
        BindItem(template);
        ContentInstance.Register(template);
        const ulong id = 0xfedcba9876543210;
        var photo = new Photo(1, id, pixels);
        Item paper = PhotoPrint.Create(photo);
        var print = (PhotoPrint)paper.ModItem;
        var copy = (PhotoPrint)paper.Clone().ModItem;
        copy.Picture.Pixels[3]++;
        Check(paper.maxStack == 1 && print.Picture.Pixels.SequenceEqual(pixels) &&
            copy.Picture.Pixels[3] != pixels[3], "Independent item pixels");
        bool placed = false;
        PhotoPrint.Place((_, _, _, _) => placed = true, 0, 0, paper, 1);
        Check(!placed && !PhotoPrint.Fits(_ => true, paper) && PhotoPrint.Fits(_ => true, gear), "Reject both item frame paths");
        PhotoPrint.Place((_, _, _, _) => placed = true, 0, 0, gear, 1);
        Check(placed, "Forward ordinary item frame placement");

        var tag = new TagCompound();
        print.SaveData(tag);
        var restored = new PhotoPrint();
        restored.LoadData(tag);
        Check(restored.Picture.PhotoId == id && restored.Picture.Pixels.SequenceEqual(pixels), "Item save");
        byte[] wire = Bytes(print.NetSend);
        restored.NetReceive(new BinaryReader(new MemoryStream(wire)));
        Check(wire.Length == 10377 && restored.Picture.PhotoId == id && restored.Picture.Pixels.SequenceEqual(pixels), "Item net");
        restored.NetReceive(new BinaryReader(new MemoryStream(wire[..^1])));
        Check(!restored.Picture.Valid, "Short item");
        tag["Pixels"] = new byte[10369];
        restored.LoadData(tag);
        Check(!restored.Picture.Valid, "Long item");
        tag["Pixels"] = "broken";
        restored.LoadData(tag);
        Check(!restored.Picture.Valid, "Malformed tag type");
        restored.NetReceive(new BinaryReader(new MemoryStream([.. wire, 0])));
        Check(!restored.Picture.Valid, "Trailing item data");

        // Bind the exact SDK style copied by the mod, with the actual guard delegates.
        var tile = new PhotoFrameTile();
        typeof(ModBlockType).GetProperty("Type").SetValue(tile, TileID.Painting6X4);
        ContentInstance.Register(tile);
        var style = TileObjectData.GetTileData(tile.Type, 0);
        Check(style.AnchorWall && style.CoordinateFullWidth == 108 && style.CoordinateFullHeight == 72 &&
            style.Origin.X == 2 && style.Origin.Y == 2 && !tile.CanDrop(0, 0), "6x4 style and no default drop");
        var entity = new PhotoFrameEntity();
        entity.RegisterTileEntityID(100);
        ContentInstance.Register(entity);
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
        var hooks = typeof(TileLoader).GetField("HookCanPlace", hidden);
        object original = hooks.GetValue(null);
        hooks.SetValue(null, new Func<int, int, int, bool>[] { new SteelGuard().CanPlace, new GroveGuard().CanPlace,
            new HarborRoomGuard().CanPlace });
        Player player = Main.player[0];
        player.selectedItem = 0;
        player.inventory[0] = paper;
        const short x = 767, y = 212;
        player.Center = new Point(x + 2, y + 2).ToWorldCoordinates();
        Check(PhotoFrameEntity.Hang(player, 0, x, y, 1) == HangResult.Invalid, "Wrong print ID");
        Check(PhotoFrameEntity.Hang(player, 0, x, y + 10, id) == HangResult.Invalid, "Outside build range");
        player.Center = new Point(776, 232).ToWorldCoordinates();
        Check(PhotoFrameEntity.Hang(player, 0, 774, 230, id) == HangResult.Invalid, "City entrance protected");
        player.Center = new Point(x + 2, y + 2).ToWorldCoordinates();
        Tile corner = Main.tile[x + 5, y + 3];
        ushort wall = corner.WallType;
        corner.WallType = WallID.None;
        Check(PhotoFrameEntity.Hang(player, 0, x, y, id) == HangResult.Invalid, "Last cell missing wall");
        corner.WallType = wall;
        for (int i = 0; i < 128; i++) entity.Place(100 + i, 600);
        Check(PhotoFrameEntity.Hang(player, 0, x, y, id) == HangResult.Full, "128 frame cap");
        for (int i = 0; i < 128; i++) entity.Kill(100 + i, 600);
        SteelNetwork.Hang(player, id, x, y);
        var framed = PhotoFrameEntity.At(x, y);
        Check(framed != null && framed.IsTileValidForEntity(x, y) && player.inventory[0].IsAir &&
            corner.TileFrameX == 90 && corner.TileFrameY == 54 && framed.Picture.Pixels.SequenceEqual(pixels), "Hang and consume");
        var world = new TagCompound();
        framed.SaveData(world);
        var loaded = new PhotoFrameEntity();
        loaded.LoadData(world);
        Check(loaded.Picture.PhotoId == id && loaded.Picture.Pixels.SequenceEqual(pixels), "Frame world save");
        byte[] metadata = Bytes(framed.NetSend);
        loaded.NetReceive(new BinaryReader(new MemoryStream(metadata)));
        Check(metadata.Length == 9 && loaded.Picture.PhotoId == id && loaded.Picture.Pixels == null, "Metadata-only section");
        tile.KillMultiTile(x, y, 0, 0);
        tile.KillMultiTile(x, y, 0, 0);
        Item drop = Main.item.Single(i => i is { active: true, ModItem: PhotoPrint });
        Check(PhotoFrameEntity.At(x, y) == null && drop.ModItem is PhotoPrint returned && returned.Picture.PhotoId == id &&
            returned.Picture.Pixels.SequenceEqual(pixels), "Single original print returned");
        drop.active = false;
        for (int i = x; i < x + 6; i++)
        for (int j = y; j < y + 4; j++) Main.tile[i, j].ClearTile();
        PhotoPackets(player, gear, photo, x, y);
        hooks.SetValue(null, original);
        player.inventory[0] = new Item();
        Console.WriteLine("PASS  Steel camera shelf, RGB565, item frames, 6x4 wall placement, recovery, saves, 128 cap and 152-156");
    }

    private static void PhotoPackets(Player player, Item gear, Photo photo, short x, short y)
    {
        ulong id = photo.PhotoId;
        var capture = new PhotoPacket(PacketType.SteelCapture, 1, Pixels: photo.Pixels);
        var hang = new PhotoPacket(PacketType.SteelHang, 2, 0, x, y, id);
        var result = new PhotoPacket(PacketType.SteelHangResult, 2, Id: id);
        var request = new PhotoPacket(PacketType.SteelPhotoRequest, X: x, Y: y, Id: id);
        var response = request with { Type = PacketType.SteelPhotoData, Pixels = photo.Pixels };
        foreach (var (packet, len, server) in new[] { (capture, 10375, true), (hang, 18, true), (result, 15, false),
            (request, 13, true), (response, 10381, false) })
        {
            byte[] encoded = Bytes(packet.Write);
            PhotoPacket? Read(int size, bool receiving) => PhotoPacket.Read((PacketType)encoded[0],
                new BinaryReader(new MemoryStream(encoded[1..])), size, receiving);
            Check(encoded.Length == len && Read(len, server) is { } decoded && Bytes(decoded.Write).SequenceEqual(encoded) &&
                Read(len - 1, server) == null && Read(len + 1, server) == null && Read(len, !server) == null,
                $"Wire format and direction {packet.Type}");
        }

        static void Receive(byte[] bytes, int sender = 0, int extra = 0)
        {
            using var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write((ushort)(4 + bytes.Length + extra));
            w.Write((byte)250);
            w.Write((byte)0);
            w.Write(bytes);
            stream.Position = 4;
            PacketHandler.Handle(new BinaryReader(stream), sender);
        }
        var inbox = (GroveTests.Inbox)Netplay.Clients[0].Socket;
        inbox.Frames.Clear();
        Main.netMode = NetmodeID.Server;
        player.inventory[0] = gear;
        byte[] valid = Bytes(capture.Write);
        byte[] bad = (byte[])valid.Clone();
        bad[6] = 2;
        Receive(bad);
        Receive(valid[..^1], extra: 1);
        Receive([.. valid, 0]);
        Netplay.Clients[0].State = 1;
        Receive(valid);
        Netplay.Clients[0].State = 10;
        Receive(Bytes((capture with { Slot = 50 }).Write));
        Receive(Bytes((hang with { X = -1 }).Write));
        Check(player.GetModPlayer<SteelPlayer>().LastPhotoSequence == 0, "Reject version, short buffer, tail, slot, bounds and unjoined");
        player.inventory[0] = PhotoPrint.Create(photo);
        Receive(valid);
        Check(inbox.Frames.Count == 0, "No camera");
        player.inventory[0] = gear;
        Receive(Bytes((capture with { Seq = 2 }).Write));
        Receive(Bytes((capture with { Seq = 3 }).Write));
        Check(inbox.Frames.Count(f => f[2] == MessageID.InstancedItem && f.Length > 10368) == 1, "Private rate-limited print");
        var steel = player.GetModPlayer<SteelPlayer>();
        for (uint n = 4; n <= 5; n++)
        {
            steel.NextCapture = 0;
            Receive(Bytes((capture with { Seq = n }).Write));
        }
        int[] reserved = Enumerable.Range(0, Main.maxItems).Where(i => Main.timeItemSlotCannotBeReusedFor[i] > 0 &&
            Main.item[i].ModItem is PhotoPrint).ToArray();
        Check(reserved.Length == 3 && !SteelNetwork.CanPrint(player), "Bound private prints per connection");
        steel.NextCapture = 0;
        Main.myPlayer = Main.maxPlayers;
        Receive(Bytes((capture with { Seq = 6 }).Write));
        Main.myPlayer = player.whoAmI;
        Check(inbox.Frames.Count(f => f[2] == MessageID.InstancedItem) == 3 &&
            System.Text.Encoding.UTF8.GetString(inbox.Frames.Last()).Contains("PrintBusy"),
            "Fourth print rejected with a private inventory notice");
        Item[] bag = player.inventory;
        int empty = Array.FindIndex(bag, 0, 50, item => item.IsAir);
        bag[empty] = Main.item[reserved[0]].Clone();
        SteelNetwork.ReapPrints();
        Check(Main.timeItemSlotCannotBeReusedFor[reserved[0]] == 0, "Inventory arrival releases only its reservation");
        bag[empty] = new Item();
        Check(SteelNetwork.CanPrint(player), "Pickup frees print budget");
        player.inventory = Enumerable.Range(0, bag.Length).Select(i => new Item(ItemID.Wood)).ToArray();
        Check(!SteelNetwork.CanPrint(player), "No private drop into full inventory");
        player.inventory = bag;
        Main.timeItemSlotCannotBeReusedFor[reserved[1]] = 0;
        SteelNetwork.ReapPrints();
        Check(Main.timeItemSlotCannotBeReusedFor[reserved[2]] > 0, "Timeout leaves other prints alone");
        SteelNetwork.ReapPrints(player);
        Check(Main.timeItemSlotCannotBeReusedFor[reserved[2]] == 0, "Disconnect releases remaining reservation");

        player.inventory[0] = PhotoPrint.Create(photo);
        inbox.Frames.Clear();
        player.Center = new Point(776, 232).ToWorldCoordinates();
        Receive(Bytes((hang with { Seq = 7, X = 774, Y = 230 }).Write));
        Check(inbox.Frames.Single()[4..].SequenceEqual(Bytes((result with { Seq = 7, Result = HangResult.Invalid }).Write)) &&
            PhotoFrameEntity.At(774, 230) == null, "Rejected protected wall returns failure");
        inbox.Frames.Clear();
        player.Center = new Point(x + 2, y + 2).ToWorldCoordinates();
        (bag[0], bag[empty]) = (bag[empty], bag[0]);
        Receive(Bytes((hang with { Seq = 8 }).Write));
        Check(PhotoFrameEntity.At(x, y) == null && bag[empty].ModItem is PhotoPrint &&
            inbox.Frames.Single()[^1] == (byte)HangResult.Invalid, "Moved print cannot be hung from a stale slot");
        (bag[0], bag[empty]) = (bag[empty], bag[0]);
        inbox.Frames.Clear();
        var other = (GroveTests.Inbox)Netplay.Clients[1].Socket;
        Netplay.Clients[1].State = 10;
        other.Frames.Clear();
        NetMessage.buffer[1].broadcast = true;
        Receive(Bytes((hang with { Seq = 9 }).Write));
        var frame = PhotoFrameEntity.At(x, y);
        Check(frame != null && inbox.Frames.Any(f => f[2] == 250 && f[4] == 154 && f[^1] == 0) &&
            bag[0].IsAir && other.Frames.Any(f => f[2] == MessageID.SyncEquipment && f[3] == player.whoAmI),
            "Authority consumes and broadcasts the original slot");
        NetMessage.buffer[1].broadcast = false;
        Netplay.Clients[1].State = 1;
        Receive(Bytes((hang with { Seq = 9 }).Write));
        bag[0] = PhotoPrint.Create(photo);
        player.Center = new Point(x + 8, y + 2).ToWorldCoordinates();
        Receive(Bytes((hang with { Seq = 10, X = (short)(x + 6) }).Write));
        Check(inbox.Frames.Count(f => f[2] == 250 && f[4] == 154 && f[^1] == 0) == 1 &&
            inbox.Frames.Last()[^1] == (byte)HangResult.Invalid && !bag[0].IsAir &&
            PhotoFrameEntity.At(x + 6, y) == null, "Replay or duplicate ID cannot create another frame");
        bag[0] = PhotoPrint.Create(photo with { PhotoId = id - 1 });
        Check(PhotoFrameEntity.Hang(player, 0, x + 6, y, id - 1) == HangResult.Success,
            "The second wall is otherwise valid");
        PhotoFrameEntity.At(x + 6, y).Kill(x + 6, y);
        for (int i = x + 6; i < x + 12; i++)
        for (int j = y; j < y + 4; j++) Main.tile[i, j].ClearTile();
        player.Center = new Point(x + 2, y + 2).ToWorldCoordinates();
        bag[0] = PhotoPrint.Create(photo);
        inbox.Frames.Clear();
        int sx = Netplay.GetSectionX(x), sy = Netplay.GetSectionY(y);
        Netplay.Clients[0].TileSections[sx, sy] = false;
        Receive(Bytes(request.Write));
        Netplay.Clients[0].TileSections[sx, sy] = true;
        Receive(Bytes((request with { Id = id - 1 }).Write));
        Receive(Bytes((request with { X = (short)(x + 1) }).Write));
        Check(inbox.Frames.Count == 0, "Wrong section, ID or location");
        Receive(Bytes(request.Write));
        Receive(Bytes(request.Write));
        byte[] reply = inbox.Frames.Single()[4..];
        uint now = Main.GameUpdateCount;
        for (short i = 1; i < 12; i++)
            Check(steel.AllowPhoto(request with { X = (short)(x + i) }, now), "Distinct photo in sliding window");
        Check(!steel.AllowPhoto(request with { Id = 1 }, now + 59) &&
            Main.player[1].GetModPlayer<SteelPlayer>().AllowPhoto(request, now) &&
            steel.AllowPhoto(request, now + 60) && !steel.AllowPhoto(request, now + 61),
            "Per-connection budget and same-frame suppression expire after 60 ticks");
        Check(reply.SequenceEqual(Bytes(response.Write)), "Late join response");
        Main.netMode = NetmodeID.MultiplayerClient;
        var connection = Netplay.Connection;
        var sent = new GroveTests.Inbox();
        Netplay.Connection = new RemoteServer { Socket = sent, State = 10 };
        typeof(ModNet).GetMethod("SetModNetDiagnosticsUI", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, [Array.Empty<Mod>()]);
        frame.NetReceive(new BinaryReader(new MemoryStream(Bytes(frame.NetSend))));
        Receive(reply, 256);
        Check(!frame.Picture.Valid, "Unsolicited photo data");
        Check(PhotoTextureCache.Get(frame, out _) == null && PhotoTextureCache.Get(frame, out _) == null &&
            sent.Frames.Single()[4..].SequenceEqual(Bytes(request.Write)), "Lazy, throttled request from section metadata");
        Receive(reply, 0);
        Receive(Bytes((response with { Id = id + 1 }).Write), 256);
        Check(!frame.Picture.Valid, "Spoofed data or changed frame");
        Receive(reply, 256);
        Check(frame.Picture.Pixels.SequenceEqual(photo.Pixels) && frame.RequestedUntil == 0, "Late join restores requested photo");

        SteelNetwork.Hang(player, id, x, y);
        Check(SteelNetwork.Hanging && bag[0].IsAir, "No movable original during hang");
        SteelNetwork.Hang(player, id, x, y);
        uint seq = BitConverter.ToUInt32(sent.Frames.Single(f => f[2] == 250 && f[4] == 153), 5);
        Receive(Bytes((result with { Seq = seq + 1 }).Write), 256);
        Receive(Bytes((result with { Seq = seq, Id = id - 1 }).Write), 256);
        Receive(Bytes((result with { Seq = seq, Slot = 1 }).Write), 256);
        Check(SteelNetwork.Hanging && bag[0].IsAir, "Foreign receipts leave the print in escrow");
        bag[0] = gear;
        Receive(Bytes((result with { Seq = seq }).Write), 256);
        Check(!SteelNetwork.Hanging && bag[0] == gear && !bag.Any(i => i.ModItem is PhotoPrint),
            "Success cannot consume a replacement or leave a movable copy");
        bag[0] = PhotoPrint.Create(photo);
        SteelNetwork.Hang(player, id, x, y);
        bag[0] = gear;
        byte[] failure = Bytes((result with { Seq = seq + 1, Result = HangResult.Invalid }).Write);
        Receive(failure, 256);
        Receive(failure, 256);
        Check(!SteelNetwork.Hanging && bag[0] == gear && bag.Count(i => i.ModItem is PhotoPrint) == 1 &&
            bag[empty].ModItem is PhotoPrint refund && refund.Picture.PhotoId == id,
            "Failure refunds once into a free slot without overwriting new contents");
        bag[empty] = new Item();
        Netplay.Connection = connection;
        PhotoFrameEntity.Remove(x, y);
        for (int i = x; i < x + 6; i++)
        for (int j = y; j < y + 4; j++) Main.tile[i, j].ClearTile();
        Main.netMode = NetmodeID.SinglePlayer;
    }

    // Suppress native allocation and disposal in the headless harness. Exercise the
    // actual FNA event subscriptions, dictionary eviction and IDisposable dispatch.
    private sealed class OfflineTexture : Texture2D
    {
        private OfflineTexture() : base(null, 1, 1) { }
        internal int Releases;
        protected override void Dispose(bool disposing) { if (disposing) Releases++; }
    }

    private static void DeviceReset()
    {
        var view = new SteelView();
        var graphics = (GraphicsDevice)RuntimeHelpers.GetUninitializedObject(typeof(GraphicsDevice));
        GC.SuppressFinalize(graphics);
        view.Attach(graphics);
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        object scene = typeof(SteelView).GetField("Cityscape", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var cache = (Dictionary<SteelScene.Image, (Texture2D, ulong)>)scene.GetType().GetField("cache", hidden).GetValue(scene);
        string[] events = ["DeviceResetting", "DeviceReset", "DeviceLost"];
        foreach (string name in events)
        {
            var texture = (OfflineTexture)RuntimeHelpers.GetUninitializedObject(typeof(OfflineTexture));
            GC.SuppressFinalize(texture);
            cache[new SteelScene.Image(SteelScene.Layer.Street, 2)] = (texture, Main.GameUpdateCount);
            var handler = (Delegate)typeof(GraphicsDevice).GetField(name, hidden).GetValue(graphics);
            handler.DynamicInvoke(graphics, EventArgs.Empty);
            handler.DynamicInvoke(graphics, EventArgs.Empty);
            Check(cache.Count == 0 && texture.Releases == 1, "Release street chunks exactly once on " + name);
        }
        view.Unload();
        Check(events.All(name => typeof(GraphicsDevice).GetField(name, hidden).GetValue(graphics) == null),
            "Detach all street cache event handlers");
    }

    private static void Assets()
    {
        var keys = new HashSet<string> { "Ticket", "Denied", "Talk", "Night", "PhotoNotice", "PhotoTake",
            "PhotoRetry", "PhotoCancel", "HangInvalid", "HangFull", "PrintBusy" };
        for (int n = 20; n <= 27; n++) keys.Add("Room" + n);
        for (int n = 0; n <= 3; n++) keys.Add("Alert" + n);
        foreach (string topic in new[] { "Evacuate", "Local", "Flight", "Robot", "Cosplay" })
            for (int i = 0; i < 3; i++) keys.Add(topic + i);
        int files = 0;
        void Sheet(string group, string name, int w, int h)
        {
            byte[] data = File.ReadAllBytes($"Content/{group}/SteelShudder/{name}.png");
            Check(BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16)) == w &&
                BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20)) == h && data[25] == 6,
                $"City sprite {name} expected RGBA {w}x{h}");
            files++;
        }
        foreach (Type type in typeof(SteelTests).Assembly.GetTypes().Where(t => !t.IsAbstract &&
            t.Namespace?.StartsWith("FracturedRefrain.Content.") == true && (t.Namespace.EndsWith(".SteelShudder") || t == typeof(SteelCamera))))
        {
            if (!typeof(ModType).IsAssignableFrom(type)) continue;
            string name = type.Name;
            string group = type.Namespace.Split('.')[2];
            if (group != "Mounts") keys.Add(name + (group is "Tiles" or "Walls" ? ".MapEntry" : ".DisplayName"));
            switch (Activator.CreateInstance(type))
            {
                case SteelResident:
                    keys.Add(name + ".Line0");
                    keys.Add(name + ".Line1");
                    Sheet(group, name, 56, 58 * 6);
                    break;
                case SteelUnit unit:
                    Sheet(group, name, unit.Kind < 2 ? 56 : 152, (unit.Kind < 2 ? 58 : 68) * 4);
                    break;
                case ModProjectile shot:
                    (int w, int h) = shot switch
                    {
                        SteelRound => (8, 24), RoundBurst => (44, 44), SteelShell => (28, 16), SteelTracer => (24, 6),
                        _ => throw new Exception(name)
                    };
                    Sheet(group, name, w, h);
                    break;
                case ModItem item:
                    keys.Add(name + ".Tooltip");
                    (int x, int y) = item switch
                    {
                        SteelCamera => (36, 26), CityFood => (28, 28), StreetWear => (26, 26), IndustrialBulletCore => (24, 24),
                        SmartMechanicalArm or FoldingScooter or SharedBike => (36, 28),
                        _ when name.EndsWith("Bullet") => (12, 26), _ => (32, 32)
                    };
                    Sheet(group, item is SteelCamera ? "Tools/" + name : name, x, y);
                    break;
                case ModMount:
                    Sheet(group, name, 80, 44 * 4);
                    break;
                case ModBuff:
                    keys.Add(name + ".Description");
                    Sheet(group, name, 32, 32);
                    break;
                case ModWall:
                    Sheet(group, name, 468, 180);
                    break;
                case ModTile:
                    (int width, int height) = name switch
                    {
                        "CityStoneTile" or "PavingBrickTile" or "WhitePanelTile" or "CurtainGlassTile" => (288, 270),
                        "PhotoFrameTile" => (108, 72), "CityBedTile" => (144, 36), "OfficeChairTile" => (36, 36), "RefrigeratorTile" => (36, 114),
                        "PendantLightTile" => (108, 54), "StreetLampTile" => (72, 90), "ShopSignTile" => (108, 36),
                        _ => (54, 36)
                    };
                    Sheet(group, name, width, height);
                    break;
                default: throw new Exception(name);
            }
        }
        keys.Add("RefrigeratorTile.ContainerName");
        Sheet("Items", "StreetCap_Head", 40, 1120);
        Sheet("Items", "StreetJacket_Body", 360, 224);
        Sheet("Items", "StreetJeans_Legs", 40, 1120);
        foreach (string lang in new[] { "en-US", "zh-Hans" })
        {
            var hjson = Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.SteelShudder.hjson");
            using var json = System.Text.Json.JsonDocument.Parse(hjson.ToString());
            var actual = new HashSet<string>();
            void Visit(System.Text.Json.JsonElement e, string path)
            {
                if (e.ValueKind == System.Text.Json.JsonValueKind.Object)
                    foreach (var property in e.EnumerateObject())
                        Visit(property.Value, path == "" ? property.Name : path + "." + property.Name);
                else
                    Check(actual.Add(path) && !string.IsNullOrWhiteSpace(e.GetString()), lang + " " + path);
            }
            Visit(json.RootElement, "");
            Check(keys.SetEquals(actual), lang + " missing " + string.Join(",", keys.Except(actual)) +
                " unexpected " + string.Join(",", actual.Except(keys)));
        }
        Console.WriteLine($"PASS  Steel {files} sprite sheets and {keys.Count} bilingual keys");
    }
}
