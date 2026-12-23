using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Items.ShamanGrove;
using FracturedRefrain.Content.NPCs.ShamanGrove;
using FracturedRefrain.Content.Projectiles.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Net;
using Terraria.Net.Sockets;

internal static class GroveTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    // Use existing SDK IDs in place of ID tables normally extended by tML at mod load.
    private static NPC Bind(ModNPC mod, int slot, int type)
    {
        var npc = new NPC { active = true, whoAmI = slot, type = type };
        Main.npc[slot] = npc;
        typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(mod, npc);
        typeof(NPC).GetProperty("ModNPC").SetValue(npc, mod);
        mod.SetDefaults();
        npc.life = npc.lifeMax;
        ContentInstance.Register(mod);
        return npc;
    }

    internal static void Legacy(HarborPlayer a)
    {
        Check(Grove.Pools.SequenceEqual([(4298, 4331, 9), (4350, 4395, 12), (4714, 4752, 10), (4771, 4802, 8)]),
            "Original pools");
        foreach (var (left, right, _) in Grove.Pools)
            Check(Grove.IsCursedWater(new((left + right) / 2, Grove.Water)), "Original cursed water");
        foreach (int x in new[] { 4129, 4981 })
        {
            a.Player.Center = new(x * 16, 1052 * 16);
            a.Constrain();
            Check(Math.Abs(a.Player.Center.X - x * 16) == 96 * 16 &&
                StarTide.Submerged(a.Player.Center), "Old tide wrap");
        }
        int[] doors = [4459, 4522, 4641, 4501, 4609, 4601];
        for (int id = HarborMap.Count; id <= Grove.Secret; id++)
        {
            Point door = Grove.Door(id);
            Check(door.X == doors[id - HarborMap.Count], "Original door");
            a.Player.Bottom = door.ToWorldCoordinates(8, 0);
            a.Enter(id);
            Check(a.Room == id && a.Player.Bottom == Grove.Entry(id).ToWorldCoordinates(8, 0), "Old entry");
            a.Leave();
            Check(a.Room == -1 && a.Player.Bottom == door.ToWorldCoordinates(8, 0), "Old exit");
        }
        CheckRoutes(4555);
        Console.WriteLine("PASS  7200-wide legacy tides, four original pools, six doors and eight routes");
    }

    private static void CheckRoutes(int center)
    {
        (int Left, int Right, int Floor)[] expected = [(4406,4406,235), (4604,4604,235), (4814,4814,235),
            (5036,5036,235), (5246,5246,235), (center + 2,center + 12,1044), (center + 22,center + 37,1044),
            (center - 23,center + 21,1004)];
        for (int i = 0; i < expected.Length; i++)
            Check(GroveResident.Route(i) == expected[i], $"Resident {i} at {center}");
    }

    internal static void Run(HarborPlayer a, HarborPlayer b)
    {
        a.Shore(3);
        b.Shore(3);
        Main.myPlayer = 0;
        GroveResident[] residents = [new GroveHerbalist(), new GroveChief(), new GroveCarver(), new GroveWeaver(),
            new GroveShaman(), new GroveKeeper(), new GroveCourier(), new GroveLookout()];
        var leaf = ModContent.GetInstance<EmeraldLeaf>();
        leaf.SetDefaults();
        Check(!leaf.Item.consumable && leaf.Item.maxStack == 1 && leaf.Item.Size == new Vector2(32), "Emerald leaf");
        for (int i = 0; i < Main.maxItems; i++)
            Main.item[i] = new Item();
        Routes(residents, a, b);
        GroveWaterTests.Run(residents, a, b);
        Gift(residents, a, b);
        Spawns(a, b);
        Flight(a);
        Packets(residents, a, b);
        Assets(residents);
        Main.netMode = NetmodeID.SinglePlayer;
        Console.WriteLine("PASS  Grove patrols, eight conversations, gifts and recovery, spawn pools, four weapons, wards, Master stats, Grove/Neon/harbor flight, packets 33-35, sprites and bilingual text");
    }

    private static void Routes(GroveResident[] residents, HarborPlayer a, HarborPlayer b)
    {
        var guard = new GroveGuard();
        CheckRoutes(7100);
        for (int i = 0; i < residents.Length; i++)
        {
            var resident = residents[i];
            var npc = Bind(resident, i, 100 + i);
            NPCID.Sets.NPCBestiaryDrawOffset.Remove(npc.type);
            resident.SetStaticDefaults();
            npc.Bottom = GroveResident.Start(i);
            var (left, right, floor) = GroveResident.Route(i);
            Check(resident.Id == i && resident.Room == (i < 5 ? 14 + i : -1) &&
                npc.Bottom == new Vector2((left + right + 1) * 8, floor * 16), $"Route {i}");
            a.Room = resident.Room;
            a.Player.Bottom = b.Player.Bottom = npc.Bottom;
            b.Room = a.Room == 14 ? 15 : 14;
            Check(resident.CanTalk(a.Player) && !resident.SameSpace(b.Player) && !resident.CanTalk(b.Player), $"Room {i}");
            for (int x = left - 1; x <= right + 1; x++)
            {
                bool damaged = false;
                Check(Main.tile[x, floor].HasTile && !guard.CanKillTile(x, floor, 0, ref damaged) &&
                    !guard.CanPlace(x, floor - 2, TileID.Stone), $"Protected footing {i}/{x}");
                for (int h = 1; h <= 3; h++)
                    Check(!Main.tile[x, floor - h].HasTile, $"Clear of furniture {i}/{x}");
            }
            bool west = false, east = false;
            for (int tick = 0; tick < 2500; tick++)
            {
                resident.AI();
                npc.position += npc.velocity;
                float x = npc.Bottom.X;
                west |= x == left * 16 + 8;
                east |= x == right * 16 + 8;
                Check(x >= left * 16 + 8 && x <= right * 16 + 8 && npc.Bottom.Y == floor * 16 &&
                    Grove.Sanctuary(npc.Center.ToTileCoordinates()) && !Collision.SolidCollision(npc.position, npc.width, npc.height),
                    $"Patrol {i}/{tick}");
            }
            Check(west && east, $"Both ends of patrol {i}");
            if (i >= 5)
            {
                a.Player.Bottom = npc.Bottom;
                typeof(Player).GetProperty("talkNPC").SetValue(a.Player, npc.whoAmI);
                resident.AI();
                Check(npc.velocity == Vector2.Zero && npc.ai[2] == 1, "Stop to talk");
                typeof(Player).GetProperty("talkNPC").SetValue(a.Player, -1);
                resident.AI();
                Check(npc.ai[2] == 0, "Resume patrol");
            }
            npc.Bottom += new Vector2(40 * 16, 50);
            Check(!resident.CanTalk(a.Player), "Off-route resident");
            resident.AI();
            Check(npc.Bottom.Y == floor * 16 && npc.Bottom.X == right * 16 + 8, $"Return {i}");
        }
    }

    private static void Gift(GroveResident[] residents, HarborPlayer a, HarborPlayer b)
    {
        var state = a.Player.GetModPlayer<GrovePlayer>();
        var second = b.Player.GetModPlayer<GrovePlayer>();
        GroveReply Visit(int id)
        {
            a.Room = residents[id].Room;
            a.Player.Bottom = residents[id].NPC.Bottom;
            return state.Talk(residents[id]);
        }
        Check(Visit(1) == GroveReply.Normal && Visit(1) == GroveReply.Normal && state.TalkedMask == 2, "Early chief");
        foreach (int id in new[] { 0, 3, 7, 5, 4, 6, 2 })
            Check(Visit(id) == GroveReply.Normal, $"No gift from {id}");
        Check(state.TalkedMask == 255 && !state.ReceivedEmeraldLeaf && second.TalkedMask == 0, "Personal introductions");
        for (int i = 0; i < 50; i++)
            a.Player.inventory[i] = new Item { type = ItemID.StoneBlock, stack = 1 };
        Check(Visit(1) == GroveReply.Full && !state.ReceivedEmeraldLeaf, "Full bag");
        a.Player.inventory[49] = new Item();
        Check(Visit(1) == GroveReply.Gift && state.ReceivedEmeraldLeaf && Visit(1) == GroveReply.Normal, "Only one gift");
        var drop = Main.item.Single(item => item is { active: true, type: ItemID.Emerald });
        drop.active = false;
        a.Player.inventory[0] = drop;
        for (int tick = 0; tick < 90; tick++)
            state.PostUpdate();
        Check(Visit(1) == GroveReply.Normal, "Already carrying leaf");
        a.Player.inventory[0] = new Item();
        Check(Visit(1) == GroveReply.Replace, "Lost leaf replacement");
        var replacement = Main.item.Single(item => item is { active: true, type: ItemID.Emerald });
        replacement.active = false;
        a.Player.inventory[0] = replacement;
        for (int tick = 0; tick < 90; tick++)
            state.PostUpdate();
        HarborArcade.Exchange(a.Player, HarborAction.TradeLeaf, 0);
        Check(a.Player.HasItem(HarborArcade.FlameType) && !a.Player.HasItem(HarborArcade.LeafType), "Trade chief's gift");
        Check(Visit(1) == GroveReply.Replace && Main.item.Count(it => it is { active: true, type: ItemID.Emerald }) == 1, "Replacement after trading for the flame");
        var save = new TagCompound();
        state.SaveData(save);
        var restored = new GrovePlayer();
        restored.LoadData(save);
        Check(save.GetByte("TalkedMask") == 255 && save.GetBool("ReceivedEmeraldLeaf") &&
            restored.TalkedMask == 255 && restored.ReceivedEmeraldLeaf, "Character save");
        restored.LoadData(new TagCompound());
        Check(restored.TalkedMask == 0 && !restored.ReceivedEmeraldLeaf, "Old character");
    }

    private static void Spawns(HarborPlayer a, HarborPlayer b)
    {
        var arm = new CursedZombieArm();
        var wraith = new CursedWraith();
        Bind(arm, 8, NPCID.Zombie);
        Bind(wraith, 9, NPCID.DungeonSpirit);
        var spawn = new GroveSpawn();
        var player = a.Player;
        var pool = new Dictionary<int, float>();
        void At(int x, int y, bool water = false)
        {
            pool[0] = pool[NPCID.BlueSlime] = 1;
            spawn.EditSpawnPool(pool, new NPCSpawnInfo { Player = player, SpawnTileX = x, SpawnTileY = y, Water = water });
        }
        void Safe(Point p)
        {
            player.Center = p.ToWorldCoordinates();
            int rate = 600, cap = 6;
            spawn.EditSpawnRate(player, ref rate, ref cap);
            At(p.X, p.Y);
            Check(cap == 0 && pool.Count == 0, $"Safe area {p}");
        }
        for (int id = 14; id <= 19; id++)
        {
            a.Room = id;
            Safe(Grove.Entry(id) - new Point(0, 2));
        }
        a.Room = b.Room = -1;
        for (int x = 6950; x < 7251; x++)
            Safe(new(x, Grove.Deck));
        foreach (int x in new[] { 6510, 6730, 6949, 7251, 7470, 7689 })
        {
            player.Center = new Point(x, 1041).ToWorldCoordinates();
            int rate = 600, cap = 6;
            spawn.EditSpawnRate(player, ref rate, ref cap);
            int side = x < 6950 ? -1 : 1;
            Check(Grove.Swamp(player) == side && rate == 82 && cap == 6, $"Marsh {x}");
            At(x, 1044);
            Check(pool.Count == 2 && pool[arm.Type] == 1.3f && pool[wraith.Type] == 1, "Dry pool");
            At(x, 1049, true);
            Check(pool.Count == 2 && pool[arm.Type] == .55f && pool[wraith.Type] == 1, "Wet pool");
            At(side == -1 ? 7490 : 6680, 1044);
            Check(pool.Count == 0, "Other shore");
            At(6950, 1044);
            Check(pool.Count == 0, "Village landing");
            At(7690, 1044);
            Check(pool.Count == 0, "Offshore landing");
        }
        GroveWaterTests.Shores(spawn, a, b);
        player.Center = Grove.Pier.ToWorldCoordinates();
        At(6509, 1044);
        Check(pool.ContainsKey(0), "Keep ocean pool");
        Main.netMode = NetmodeID.Server;
        var bolt = new WraithBolt();
        var projectile = new Projectile { active = true, type = ProjectileID.WoodenArrowHostile };
        typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(bolt, projectile);
        bolt.SetDefaults();
        var master = GameModeData.MasterMode;
        Check(projectile.hostile && !projectile.friendly && WraithBolt.RawDamage * 2 * master.EnemyDamageMultiplier == 138,
            "Hostile projectile Master damage");
        foreach (SwampEnemy enemy in new SwampEnemy[] { arm, wraith })
        {
            NPC npc = enemy.NPC;
            Check(enemy == arm ? npc.defense == 44 && npc.knockBackResist == .32f :
                npc.defense == 34 && npc.knockBackResist == .24f, "Base defense and knockback");
            npc.scale = 1;
            npc.ScaleStats(2, master, null);
            Check((npc.lifeMax, npc.damage) == (enemy == arm ? (4500, 150) : (3150, 138)), "Master stats");
            foreach (int side in new[] { -1, 1 })
            {
                int edge = (side < 0 ? 6950 : 7251) * 16;
                player.Center = new(edge + side * 8, 1040 * 16);
                b.Player.Center = new(edge - side * 8, 1040 * 16);
                npc.Center = player.Center + new Vector2(side * 85, 0);
                npc.velocity = new(-side * 16, 0);
                npc.ai[1] = 100;
                enemy.OnSpawn(null);
                int cooldown = 0;
                Check(enemy.CanHitPlayer(player, ref cooldown) && !enemy.CanHitPlayer(b.Player, ref cooldown), "Ward damage");
                for (int tick = 0; tick < 22; tick++)
                {
                    if (tick == 10)
                        npc.position.X -= side * 80;
                    enemy.AI();
                    npc.position += npc.velocity;
                    Check((npc.Center.X - edge) * side >= npc.width / 2 && npc.ai[1] == 0, "Ward recoil");
                }
                Check(npc.velocity.X * side > 0 && npc.ai[3] == side * 2, "Retreat");
                npc.Center = new(edge + side * 16 * 17, 1040 * 16);
                Check(!enemy.Repelled() && npc.ai[3] == side, "Resume pursuit");
                npc.target = b.Player.whoAmI;
                npc.Center = player.Center + new Vector2(side * 126 * 16, 0);
                enemy.AI();
                Check(npc.target == b.Player.whoAmI, "Ignore distant players");
                npc.Center = player.Center + new Vector2(side * 124 * 16, 0);
                enemy.AI();
                Check(npc.target == player.whoAmI, "Pursue nearby players on home shore");
                projectile.active = true;
                projectile.ai[1] = side;
                projectile.Center = player.Center + new Vector2(side * 16, 0);
                Check(bolt.CanHitPlayer(player) && !bolt.CanHitPlayer(b.Player), "Bolt target");
                projectile.velocity.X = -side * 5.6f;
                Main.netMode = NetmodeID.SinglePlayer;
                bolt.AI();
                Check(!projectile.active, "Bolt expires before crossing the ward");
                Main.netMode = NetmodeID.Server;
            }
        }
        Weapons(arm, player, b.Player);
        WraithAttacks(wraith, bolt, player);
        ArmGeometry();
        Check(Enumerable.Range(0, 4).Select(WraithElement.Tint).Distinct().Count() == 4, "Four elements");
        Main.netMode = NetmodeID.SinglePlayer;
    }

    private static byte[] Extra(ModNPC source)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        source.SendExtraAI(writer);
        return stream.ToArray();
    }

    private static void CopyState(ModNPC source, ModNPC receiver)
    {
        NPC npc = source.NPC;
        var clone = new NPC { position = npc.position, velocity = npc.velocity, scale = npc.scale,
            width = npc.width, height = npc.height, target = npc.target, gfxOffY = npc.gfxOffY };
        npc.ai.CopyTo(clone.ai, 0);
        typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(receiver, clone);
        byte[] state = Extra(source);
        using var reader = new BinaryReader(new MemoryStream(state));
        receiver.ReceiveExtraAI(reader);
        Check(reader.BaseStream.Position == state.Length && Extra(receiver).SequenceEqual(state), "ExtraAI round trip");
    }

    private static void ArmGeometry()
    {
        Check(ArmPose.StringPixel == new Rectangle(0, 0, 1, 1) && ArmPose.StringOrigin == new Vector2(0, .5f),
            "Sample a single MagicPixel texel");
        Check(WraithBolt.FrameOrigin == new Vector2(14), "Centered bolt");
        foreach (int facing in new[] { -1, 1 })
        foreach (float scale in new[] { .8f, 1f, 1.25f })
        foreach (ArmWeapon weapon in Enum.GetValues<ArmWeapon>())
        for (int frame = 0; frame <= 10; frame++)
        {
            var pose = new ArmPose(new Vector2(0, 40), 3, scale, facing, weapon, frame / 10f,
                0, 1, Vector2.UnitX * facing);
            float Foot(int x, int y) => pose.Pivot.Y +
                new Vector2((28 - x) * facing, y - 32).RotatedBy(pose.Tilt).Y * scale;
            float bottom = Math.Max(Foot(36, 32), Math.Max(Foot(42, 28), Math.Max(Foot(50, 26), Foot(52, 24))));
            Check(Math.Abs(bottom - 43) < .001f, "Crawling and raised poses stay grounded");
            Check(pose.ArrowCenter == pose.Nock + pose.Aim * 20, "Arrow tail continuity");
        }
        foreach (int x in new[] { -760, -620, -300, 300, 620, 760 })
        foreach (int y in new[] { -150, 0, 100 })
        {
            Vector2 aim = CursedBoneArrow.Aim(new Vector2(x, y), 8, Math.Sign(x));
            Vector2 v = aim * CursedBoneArrow.Speed, p = -aim * 8;
            for (int tick = 0; tick < 100; tick++)
            {
                v.Y += CursedBoneArrow.Gravity;
                if (Math.Abs(p.X + v.X) >= Math.Abs(x))
                    break;
                p += v;
            }
            float t = (x - p.X) / v.X;
            Check(t is >= 0 and <= 1 && Math.Abs(p.Y + t * v.Y - y) < .1f, $"Discrete arrow at {x},{y}");
        }
    }

    private static void WraithAttacks(CursedWraith wraith, WraithBolt bolt, Player player)
    {
        var mist = new FrostMist();
        var entity = typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity");
        entity.SetValue(mist, new Projectile { type = ProjectileID.IceBolt });
        ContentInstance.Register(mist);
        ContentInstance.Register(bolt);
        NPC ghost = wraith.NPC;
        for (int element = 0; element < 4; element++)
        {
            for (int i = 0; i < 10; i++)
                Main.projectile[i].active = false;
            ghost.ai[0] = element;
            ghost.ai[1] = 45;
            ghost.ai[3] = -1;
            ghost.Center = player.Center - new Vector2(180, 0);
            ghost.velocity = Vector2.Zero;
            ghost.netUpdate = false;
            player.velocity = new(0, 3);
            wraith.AI();
            Check(ghost.netUpdate && ghost.noGravity && ghost.noTileCollide, "Wraith warning sync");
            var other = new CursedWraith();
            CopyState(wraith, other);
            using var path = new BinaryReader(new MemoryStream(Extra(other)));
            Vector2 first = path.ReadVector2(), second = path.ReadVector2();
            player.velocity = Vector2.Zero;
            player.position.Y += 60;
            for (int tick = 47; tick <= 124; tick++)
            {
                ghost.netUpdate = false;
                wraith.AI();
                ghost.position += ghost.velocity;
                if (tick < 64)
                    Check(ghost.velocity == Vector2.Zero && !Main.projectile[0].active, "18-tick warning");
                if (tick is 64 or 124 || tick == (element == 0 ? 77 : 90))
                    Check(ghost.netUpdate, "Wraith stage update");
                if (element == 0 && tick is 64 or 76)
                    Check(Math.Abs(ghost.velocity.Length() - (tick == 64 ? 8 : 19)) < .01f, "Frost acceleration");
                if (element == 1 && tick == 76)
                    Check(Projectile.GetNextSlot() == 2 && Main.projectile[0].velocity.X < 0 &&
                        Main.projectile[1].velocity.X > 0, "Slow poison bubbles on both sides");
                if (element == 2 && tick is 64 or 79 or 80)
                    Check(Projectile.GetNextSlot() == (tick < 80 ? 3 : 6) && Main.projectile[1].velocity.Y > 0 &&
                        (tick < 80 || Math.Abs(Main.projectile[4].velocity.Y) < .01f), "Predicted and delayed fans");
                if (element == 3 && tick is 76 or 89)
                    Check(first != second && Vector2.Distance(ghost.Center, tick == 76 ? first : second) < .02f,
                        "Lightning follows both telegraphed points");
            }
            player.position.Y -= 60;
            Check(ghost.ai[1] == 0 && ghost.ai[0] == element, "Wraith cycle");
            if (element == 0)
            {
                Projectile area = Main.projectile[0];
                Check(area.type == mist.Type && area.damage == 23 && area.velocity == Vector2.Zero &&
                    Vector2.Distance(area.Center, first) < 7, "Frost trail endpoint");
                entity.SetValue(mist, area);
                mist.SetDefaults();
                Check(area.timeLeft == 80 && !mist.ShouldUpdatePosition() && area.penetrate == -1, "Lingering mist");
                area.Center = new(Grove.VillageEdge(-1) - 55, player.Center.Y);
                mist.AI();
                Check(!area.active, "Frost area cannot overlap village");
            }
        }
    }

    private static void Weapons(CursedZombieArm arm, Player player, Player village)
    {
        NPC npc = arm.NPC;
        // Exercise NewProjectile and Kill with a disconnected server and the SDK's vanilla ID tables.
        Array.Fill(NetMessage.buffer, new MessageBuffer());
        Array.Fill(Netplay.Clients, new RemoteClient());
        var entity = typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity");
        int[] ids = [ProjectileID.DeathLaser, ProjectileID.WoodenArrowHostile, ProjectileID.EyeLaser,
            ProjectileID.PinkLaser, ProjectileID.Bullet];
        ArmAttack[] attacks = [new CursedSlash(), new CursedBoneArrow(), new CursedOrb(), new CursedFamiliar(), new CursedLash()];
        for (int i = 0; i < attacks.Length; i++)
        {
            entity.SetValue(attacks[i], new Projectile { type = ids[i] });
            ContentInstance.Register(attacks[i]);
        }
        for (int i = 0; i < 10; i++)
            Main.projectile[i] = new Projectile { whoAmI = i };
        player.Center = new Point(6750, 1040).ToWorldCoordinates();
        village.Center = Grove.Fire.ToWorldCoordinates();
        npc.Center = player.Center + new Vector2(100, 0);
        int mask = 0;
        for (int roll = 0; roll < 96; roll++)
        {
            npc.netUpdate = false;
            arm.OnSpawn(null);
            Check(npc.netUpdate && npc.ai[0] is >= 0 and <= 3 && npc.ai[3] == -1, "Authority rolls weapon");
            mask |= 1 << (int)npc.ai[0];
        }
        Check(mask == 15, "Four weapons");
        Main.netMode = NetmodeID.MultiplayerClient;
        var synced = npc.ai.ToArray();
        arm.OnSpawn(null);
        Check(npc.ai.SequenceEqual(synced), "Client keeps server weapon");
        Main.netMode = NetmodeID.Server;

        Projectile Shot(int slot, int index, int expected)
        {
            Projectile p = Main.projectile[slot];
            ArmAttack attack = attacks[index];
            Check(p.active && p.type == ids[index] && p.ai[0] == npc.whoAmI && p.ai[1] == -1 &&
                p.ai[2] == arm.SpawnId, $"Spawn {index}");
            Vector2 center = p.Center;
            entity.SetValue(attack, p);
            p.friendly = p.hostile = false;
            attack.SetDefaults();
            p.Center = center;
            float master = p.damage * 2 * GameModeData.MasterMode.EnemyDamageMultiplier;
            Check(p.hostile && !p.friendly && master == expected && master is >= 132 and <= 162 &&
                attack.CanHitPlayer(player) && !attack.CanHitPlayer(village), $"Master and ward {index}");
            return p;
        }

        void Tick(int ticks)
        {
            for (int i = 0; i < ticks; i++)
                arm.AI();
        }
        foreach (ArmWeapon weapon in Enum.GetValues<ArmWeapon>())
        {
            for (int i = 0; i < 10; i++)
                Main.projectile[i].active = false;
            npc.ai[0] = (int)weapon;
            npc.ai[1] = 0;
            npc.velocity = Vector2.Zero;
            int range = weapon switch { ArmWeapon.Sword => 100, ArmWeapon.SummoningStaff => 360, _ => 360 };
            npc.Center = player.Center + new Vector2(range, 0);
            arm.AI();
            int windup = weapon switch { ArmWeapon.Sword => 20, ArmWeapon.Bow => 28, _ => 32 };
            Check(npc.ai[1] == windup && npc.velocity == Vector2.Zero, $"Windup {weapon}");
            Tick(windup - 7);
            npc.netUpdate = false;
            arm.AI();
            Check(npc.netUpdate && arm.Pose.Aim.X < 0, "Late lock");
            var other = new CursedZombieArm();
            CopyState(arm, other);
            Vector2 before = player.Center;
            player.Center = npc.Center + new Vector2(110, 0);
            Tick(5);
            Check(arm.Pose.Facing == -1 && arm.Pose.Aim == other.Pose.Aim, "Synced lock survives crossover");
            ArmPose release = arm.Pose;
            Check(!Main.projectile[0].active, $"Telegraph {weapon}");
            arm.AI();
            player.Center = before;
            int kind = (int)weapon;
            var shot = Shot(0, kind, new[] { 162, 150, 132, 132 }[kind]);
            var attack = attacks[kind];
            Check(Projectile.GetNextSlot() == (weapon == ArmWeapon.CrystalStaff ? 3 : 1), "Volley size");
            if (weapon is ArmWeapon.Sword or ArmWeapon.Bow)
                Check(attack.Effects == SpriteEffects.None && attack.DrawRotation == shot.velocity.ToRotation(),
                    "No double flip for leftward arrows and slashes");
            if (weapon == ArmWeapon.Sword)
            {
                Check(npc.velocity == new Vector2(-10.5f, -4.5f) && npc.ai[1] == -52 &&
                    shot.velocity.X < 0 && shot.timeLeft == 22, "Sword lunge and short wave");
                Tick(16);
                Check(npc.ai[1] == 16 && !Main.projectile[1].active, "Missed lunge follow-up warning");
                Tick(16);
                Shot(1, kind, 162);
                entity.SetValue(attack, shot);
                Tick(16);
                Check(npc.ai[1] == -36, "No third lunge");
            }
            if (weapon == ArmWeapon.Bow)
            {
                Check(Vector2.Distance(shot.Center, release.ArrowCenter) < .02f &&
                    Vector2.Distance(shot.velocity, release.Aim * 14) < .01f, "Arrow starts on full-draw shaft");
                player.velocity.Y = 4;
                Tick(11);
                Check(!Main.projectile[1].active, "Second arrow warning");
                arm.AI();
                player.velocity.Y = 0;
                var next = Shot(1, kind, 150);
                Check(next.velocity.Y > shot.velocity.Y && npc.ai[1] == -58, "Second arrow leads moving target");
                entity.SetValue(attack, shot);
                player.Center = npc.Center + new Vector2(180, 0);
                arm.AI();
                Check(arm.Pose.Facing == 1 && arm.Pose.Aim.X > 0 && npc.velocity.X < 0, "Unlock and retreat");
                player.Center = before;
                float rise = shot.velocity.Y;
                attack.AI();
                Check(rise < 0 && shot.velocity.Y > rise && shot.velocity.X < 0, "Arrow trajectory");
            }
            if (weapon == ArmWeapon.CrystalStaff)
            {
                var middle = Shot(1, kind, 132);
                var last = Shot(2, kind, 132);
                Check(shot.velocity.Y > middle.velocity.Y && middle.velocity.Y > last.velocity.Y &&
                    Vector2.Distance(middle.Center, release.StaffTip) < .02f &&
                    Vector2.Distance(middle.velocity, release.Aim * 8.5f) < .01f && npc.ai[1] == -76, "Orb fan");
                entity.SetValue(attack, shot);
            }
            if (weapon == ArmWeapon.SummoningStaff)
            {
                Check(!CursedFamiliar.CanSummon(npc.whoAmI) && CursedFamiliar.CanSummon(19) &&
                    shot.timeLeft == 150, "One short-lived familiar per arm");
                for (int i = 0; i < 70; i++)
                {
                    shot.netUpdate = false;
                    attack.AI();
                    Check(attack.Effects == (shot.velocity.X >= 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None),
                        "Familiar art faces left");
                    if (i is 19 or 20)
                        Check(shot.netUpdate == (i == 20), "Sync transition from orbit to pursuit");
                    shot.position += shot.velocity;
                    shot.timeLeft--;
                }
                Check(shot.active && shot.velocity.X < 0, "Orbit then seek");
                using var age = new MemoryStream();
                attack.SendExtraAI(new BinaryWriter(age));
                shot.timeLeft = 150;
                age.Position = 0;
                attack.ReceiveExtraAI(new BinaryReader(age));
                Check(shot.timeLeft == 80, "Late-join familiar age");
                Tick(37);
                Check(!arm.Whipping && npc.ai[1] == -73, "Out of whip range");
                npc.Center = player.Center + new Vector2(180, 0);
                arm.AI();
                Check(arm.Whipping && npc.ai[1] == 18, "Whip triggered by proximity");
                Tick(17);
                Check(!Main.projectile[1].active, "Whip warning");
                arm.AI();
                var lash = Shot(1, 4, 156);
                lash.timeLeft = CursedLash.Duration / 2;
                attacks[4].AI();
                Check(lash.active && attacks[4].Colliding(lash.Hitbox, player.Hitbox) == true &&
                    attacks[4].Colliding(lash.Hitbox, village.Hitbox) == false, "Extended lash hit");
                npc.Center = new(Grove.VillageEdge(-1) - 150, player.Center.Y);
                lash.velocity = Vector2.UnitX;
                attacks[4].AI();
                Check(!lash.active, "Lash tip crosses village edge");
                npc.Center = player.Center + new Vector2(180, 0);
                Tick(74);
                Check(arm.Whipping && npc.ai[1] == 18, "Another whip without a new summon");
                npc.Center = new(Grove.VillageEdge(-1) - 90, player.Center.Y);
                arm.AI();
                Check(!arm.Whipping && npc.ai[1] == 0, "Ward interrupts whip warning");
                npc.ai[3] = -1;
                npc.life = 0;
                attack.AI();
                Check(!shot.active, "Dead parent");
                npc.life = npc.lifeMax;
                npc.active = false;
                shot.active = true;
                attack.AI();
                Check(!shot.active, "Despawned parent");
                npc.active = shot.active = true;
                shot.ai[2]++;
                attack.AI();
                Check(!shot.active, "Reused parent slot");
                shot.ai[2] = arm.SpawnId;
                for (int i = 1; i <= 8; i++)
                {
                    Main.projectile[i].active = true;
                    Main.projectile[i].ai[0] = 20 + i;
                    Main.projectile[i].type = attack.Type;
                }
                Check(!CursedFamiliar.CanSummon(npc.whoAmI), "Global familiar cap");
            }
            foreach (int side in new[] { -1, 1 })
            {
                npc.ai[3] = shot.ai[1] = side;
                shot.active = true;
                shot.Center = new(Grove.VillageEdge(side) + side * shot.width / 2f, player.Center.Y);
                attack.AI();
                Check(!shot.active, $"Ward contact {side}/{kind}");
            }
            npc.ai[3] = -1;
        }
        for (int i = 0; i < 10; i++)
            Main.projectile[i].active = false;
    }

    private static void Flight(HarborPlayer visit)
    {
        Main.netMode = NetmodeID.Server;
        Mount.Initialize();
        var player = visit.Player;
        int capacity = player.rocketTimeMax;
        player.Center = new Point(6750, 940).ToWorldCoordinates();
        player.grappling[0] = -1;
        void Equip()
        {
            player.wingTime = player.wingTimeMax = 300;
            player.wings = player.wingsLogic = 22;
            player.rocketBoots = 3;
            player.rocketTime = player.rocketTimeMax;
            player.rocketDelay = 5;
            player.carpetTime = 100;
            player.carpet = player.canCarpet = player.empressBrooch = true;
        }
        void Grounded(string label) => Check(player.wingTime == 0 && player.wingTimeMax == 0 && player.wings == 0 &&
            player.wingsLogic == 0 && player.rocketTime == 0 && player.rocketTimeMax == 0 &&
            player.rocketBoots == 0 && player.rocketDelay == 0 && player.carpetTime == 0 &&
            !player.carpet && !player.empressBrooch && !player.mount.Active && visit.FlightExhausted, label);

        // Unified Star Sea flight limiter: 30 frames in Grove, 100 frames in Harbor and islands.
        foreach (byte region in new byte[] { Grove.Region, 0, 1, 2 })
        {
            int limit = HarborMap.FlightLimit(region);
            Check(limit == (region == Grove.Region ? 30 : 100), $"Flight limit for region {region}");
            visit.ReceiveVisit(-1, region, 2);
            visit.Room = Grove.Secret;
            visit.PostUpdateEquips();
            visit.Room = -1;
            visit.ResetEffects();
            Equip();
            player.mount.SetMount(MountID.UFO, player);
            player.velocity = new(2, -5);
            visit.PostUpdateEquips();
            Check(visit.FlightRestricted && !visit.FlightExhausted && !player.empressBrooch &&
                player.wingTimeMax == limit && player.wingTime == limit && player.carpetTime == Math.Min(100, limit) &&
                player.mount.Active, $"Region {region} initial flight budget");
            for (int i = 0; i < limit - 1; i++)
                visit.PreUpdateMovement();
            visit.PostUpdateEquips();
            Check(!visit.FlightExhausted && player.wingTime == 1 && player.velocity == new Vector2(2, -5),
                $"Region {region} frame {limit - 1}");
            visit.PreUpdateMovement();
            Grounded($"Region {region} exhausted at frame {limit}");
            Check(player.velocity.Y == 1.5f, $"Region {region} descent");
            player.mount.SetMount(MountID.Minecart, player);
            visit.PreUpdateMovement();
            Check(player.mount.Cart, $"Region {region} keeps minecart");
            player.mount.Dismount(player);
        }

        // Exemptions restore full flight and rocket capacity.
        visit.ReceiveVisit(-1, Grove.Region, 34);
        visit.ResetEffects();
        Equip();
        player.mount.SetMount(MountID.UFO, player);
        visit.PostUpdateEquips();
        visit.PreUpdateMovement();
        Check(visit.InNeonArcade && !visit.FlightRestricted && player.mount.Active && player.wings == 22 &&
            player.wingsLogic == 22 && player.wingTimeMax == 300 && player.wingTime == 300 &&
            player.rocketTimeMax == capacity && capacity > 0 && player.rocketTime == capacity &&
            player.rocketBoots == 3 && player.carpet && player.carpetTime == 100 && player.empressBrooch,
            "Neon restores full flight");
        player.mount.Dismount(player);
        visit.ReceiveVisit(-1, Grove.Region, 2);
        void Exempt()
        {
            visit.ResetEffects();
            Equip();
            visit.PostUpdateEquips();
            visit.PreUpdateMovement();
            Check(!visit.FlightRestricted && player.wingTimeMax == 300 && player.rocketTimeMax == capacity &&
                player.carpet && player.empressBrooch, "Grove flight exemptions");
        }
        visit.Room = Grove.Secret;
        Exempt();
        visit.Room = -1;
        visit.Sailing = true;
        Exempt();
        visit.Sailing = false;
        player.dead = true;
        Exempt();
        player.dead = false;
        player.ghost = true;
        Exempt();
        player.ghost = false;
        visit.ReceiveVisit(-1, Grove.Region, 2);
        visit.ResetEffects();
        Main.netMode = NetmodeID.SinglePlayer;
    }

    internal sealed class Inbox : ISocket
    {
        internal readonly List<byte[]> Frames = new();
        public void AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state = null) =>
            Frames.Add(data.AsSpan(offset, size).ToArray());
        public bool IsConnected() => true;
        public bool IsDataAvailable() => false;
        public void Close() {}
        public void Connect(RemoteAddress address) => throw new NotSupportedException();
        public void AsyncReceive(byte[] data, int offset, int size, SocketReceiveCallback callback, object state = null) =>
            throw new NotSupportedException();
        public void SendQueuedPackets() {}
        public bool StartListening(SocketConnectionAccepted callback) => false;
        public void StopListening() {}
        public RemoteAddress GetRemoteAddress() => null;
    }

    private static void Packets(GroveResident[] residents, HarborPlayer a, HarborPlayer b)
    {
        var mod = new FracturedRefrain.FracturedRefrain();
        ContentInstance.Register(mod);
        typeof(Mod).GetField("netID", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(mod, (short)0);
        typeof(ModNet).GetField("netMods", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, new Mod[] { mod });
        var inbox = new Inbox();
        Netplay.Clients[0] = new RemoteClient { State = 10, Socket = new Inbox() };
        Netplay.Clients[1] = new RemoteClient { State = 1, Socket = inbox };
        NetMessage.buffer[1] = new MessageBuffer();
        void Receive(int from, params byte[] data)
        {
            using var frame = new MemoryStream([(byte)(4 + data.Length), 0, 250, 0, .. data]);
            frame.Position = 4;
            mod.HandlePacket(new BinaryReader(frame), from);
        }
        var server = b.Player.GetModPlayer<GrovePlayer>();
        var client = a.Player.GetModPlayer<GrovePlayer>();
        client.Restore(0, false);
        Main.netMode = NetmodeID.Server;
        Receive(255, 35, 255, 1);
        Receive(1, 35, 1);
        Receive(1, 35, 3, 0, 0);
        Receive(1, 35, 254, 1);
        Receive(1, 35, 255, 2);
        Receive(1, 34, 1, 255, 1, 1);
        Check(server.TalkedMask == 0, "Invalid load or wrong direction");
        Receive(1, 35, 252, 0);
        Check(server.TalkedMask == 252 && !server.ReceivedEmeraldLeaf, "Join snapshot");
        b.Room = 14;
        var npc = residents[0].NPC;
        b.Player.Bottom = npc.Bottom;
        Receive(1, 33, 0, 0);
        Netplay.Clients[1].State = 10;
        Receive(1, 35, 255, 1);
        Receive(1, 33, 0);
        Receive(1, 33, 0, 0, 0);
        Receive(1, 33, 200, 0);
        Receive(1, 33, 0, 8);
        Receive(1, 33, 0, 1);
        npc.active = false;
        Receive(1, 33, 0, 0);
        npc.active = true;
        b.Player.dead = true;
        Receive(1, 33, 0, 0);
        b.Player.dead = false;
        b.Room = 15;
        Receive(1, 33, 0, 0);
        b.Room = 14;
        b.Player.position.X += 200;
        Receive(1, 33, 0, 0);
        Check(server.TalkedMask == 252 && inbox.Frames.Count == 0, "Reject wrong phase, length, identity, life, room or range");
        b.Player.Bottom = npc.Bottom;
        Receive(1, 33, 0, 0);
        Check(server.TalkedMask == 253 && inbox.Frames.Single().SequenceEqual(new byte[] { 9, 0, 250, 0, 34, 0, 253, 0, 0 }),
            "Server result");
        b.Room = 15;
        b.Player.Bottom = residents[1].NPC.Bottom;
        Receive(1, 33, 1, 1);
        Check(server.ReceivedEmeraldLeaf && inbox.Frames.Count == 3 && inbox.Frames[1][2] == MessageID.InstancedItem &&
            inbox.Frames[2].SequenceEqual(new byte[] { 9, 0, 250, 0, 34, 1, 255, 1, 1 }) &&
            ((Inbox)Netplay.Clients[0].Socket).Frames.Count == 0, "Private delivery");
        Main.netMode = NetmodeID.MultiplayerClient;
        Receive(0, 34, 1, 255, 1, 1);
        Receive(256, 33, 1, 1);
        Receive(256, 35, 255, 1);
        Receive(256, 34, 1, 255, 1);
        Receive(256, 34, 1, 255, 1, 1, 0);
        Receive(256, 34, 8, 255, 1, 0);
        Receive(256, 34, 1, 1, 0, 0);
        Receive(256, 34, 0, 255, 1, 1);
        Receive(256, 34, 1, 255, 0, 2);
        Receive(256, 34, 1, 255, 1, 4);
        Receive(256, 34, 1, 255, 2, 1);
        Check(client.TalkedMask == 0 && !client.ReceivedEmeraldLeaf, "Reject malformed results and client requests");
        Receive(256, inbox.Frames[2][4..]);
        Check(client.TalkedMask == 255 && client.ReceivedEmeraldLeaf, "Client receives result");
        Main.netMode = NetmodeID.Server;
        Netplay.Clients[1].State = 1;
        server.Restore(0, false);
        Receive(1, 35, 255, 1);
        Check(server.TalkedMask == 255 && server.ReceivedEmeraldLeaf, "Rejoin with leaf");
    }

    private static void Assets(GroveResident[] residents)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "Grove");
        var keys = new HashSet<string> { "Listen", "PortInfo", "EmeraldLeaf.Tooltip" };
        void Sheet(string name, int width, int height, int frames, bool weapon = false)
        {
            var png = File.ReadAllBytes(Path.Combine(weapon ? "Assets/Textures/ShamanGrove" : folder, name + ".png"));
            Check(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == width &&
                BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == height * frames && png[25] == 6, name);
            if (!weapon)
                keys.Add(name + ".DisplayName");
        }
        Sheet("Sword", 30, 68, 1, true);
        Sheet("Bow", 26, 58, 1, true);
        Sheet("CrystalStaff", 30, 68, 1, true);
        Sheet("SummoningStaff", 30, 68, 1, true);
        Sheet("WhipHandle", 14, 34, 1, true);
        Sheet("Knuckles", 14, 12, 1, true);
        Sheet("EmeraldLeaf", 32, 32, 1);
        Sheet("GroveErosion", 32, 32, 1);
        Sheet("MiasmaWard", 32, 32, 1);
        Sheet("MiasmaPotion", 24, 32, 1);
        keys.UnionWith(["Buy", "Trade", "GroveErosion.Description", "MiasmaWard.Description", "MiasmaPotion.Tooltip"]);
        foreach (var (name, width, height) in new[] { ("CursedWaterStyle", 48, 1360),
            ("CursedWaterStyle_Block", 306, 16), ("CursedWaterStyle_Slope", 72, 16), ("CursedWaterfallStyle", 512, 40) })
        {
            Sheet(name, width, height, 1);
            keys.Remove(name + ".DisplayName");
        }
        Sheet("CursedZombieArm", 56, 36, 6);
        Sheet("CursedWraith", 64, 56, 4);
        Sheet("WraithBolt", 28, 28, 4);
        Sheet("FrostMist", 28, 28, 4);
        Sheet("CursedSlash", 32, 58, 1);
        Sheet("CursedBoneArrow", 40, 12, 1);
        Sheet("CursedOrb", 24, 24, 1);
        Sheet("CursedFamiliar", 32, 32, 1);
        Sheet("CursedLash", 20, 10, 3);
        foreach (var resident in residents)
        {
            Sheet(resident.Name, 48, 62, Main.npcFrameCount[resident.Type]);
            for (int n = 0; n < 3; n++)
                keys.Add($"{resident.Name}.Line{n}");
        }
        foreach (string line in new[] { "Meet", "Gift", "Full", "Replace" })
            keys.Add("GroveChief." + line);
        foreach (string lang in new[] { "zh-Hans", "en-US" })
        {
            var root = Hjson.HjsonValue.Load(Path.Combine(folder, lang, "Mods.FracturedRefrain.ShamanGrove.hjson"));
            using var json = System.Text.Json.JsonDocument.Parse(root.ToString());
            var actual = new HashSet<string>();
            void Visit(System.Text.Json.JsonElement value, string path)
            {
                if (value.ValueKind == System.Text.Json.JsonValueKind.Object)
                    foreach (var prop in value.EnumerateObject())
                        Visit(prop.Value, path.Length == 0 ? prop.Name : path + "." + prop.Name);
                else
                    Check(actual.Add(path) && !string.IsNullOrWhiteSpace(value.GetString()), lang + " " + path);
            }
            Visit(json.RootElement, "");
            Check(keys.SetEquals(actual), lang + " missing or unexpected key");
        }
    }
}
