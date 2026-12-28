#if TEST_WALL_SHOTS
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.Configs;
using FracturedRefrain.Common.VanillaBosses;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

internal static class NativePressureChecks
{
    private static void Require(bool ok, string step)
    {
        if (!ok) throw new Exception("Boss pressure " + step);
    }

    internal static void Run()
    {
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = 255;
        var config = ModContent.GetInstance<FracturedRefrainServerConfig>();
        config.EnableVanillaBossRework = false;
        Require(!new NativeBossDamage().AppliesToEntity(Shot(ProjectileID.DeathLaser), true) &&
            !new NativeBossMovement().AppliesToEntity(Actor(NPCID.DukeFishron), true), "disabled");
        config.EnableVanillaBossRework = true;
        Damage();
        Movement();
        Console.WriteLine("PASS: boss and limb hits, child inheritance, join, movement on both peers, collision and formation.");
    }

    private static NPC Actor(int type) => new() {
        type = type, active = true, life = 100, noTileCollide = true, noGravity = true,
        width = 16, height = 16, position = new Vector2(160, 160), velocity = new Vector2(10, 0)
    };

    private static Projectile Shot(int type)
    {
        Projectile p = new();
        p.SetDefaults(type);
        p.damage = 20;
        p.owner = 255;
        return p;
    }

    private static void Damage()
    {
        var template = new NativeBossDamage();
        typeof(GlobalProjectile).GetProperty("PerEntityIndex").SetValue(template, (short)0);
        ContentInstance.Register(template);
        NativeBossDamage Attach(Projectile p, IEntitySource source)
        {
            var hook = new NativeBossDamage();
            Require(hook.AppliesToEntity(p, true), $"hostile type {p.type}");
            typeof(Projectile).GetField("_globals", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(p, new GlobalProjectile[] { hook });
            hook.OnSpawn(p, source);
            return hook;
        }
        float Hit(Projectile p)
        {
            var modifiers = new Player.HurtModifiers();
            p.GetGlobalProjectile<NativeBossDamage>().ModifyHitPlayer(p, Main.player[1], ref modifiers);
            return modifiers.GetDamage(p.damage * 6, 30, 1);
        }
        foreach (var (shooter, type) in new[] {
            (NPCID.SlimeSpiked, ProjectileID.SpikedSlimeSpike),
            (NPCID.MoonLordHead, ProjectileID.PhantasmalDeathray),
            (NPCID.MoonLordFreeEye, ProjectileID.PhantasmalSphere),
            (NPCID.Deerclops, ProjectileID.DeerclopsIceSpike),
            (NPCID.QueenBee, ProjectileID.QueenBeeStinger),
            (NPCID.QueenSlimeBoss, ProjectileID.QueenSlimeSmash),
            (NPCID.MartianSaucer, ProjectileID.SaucerDeathray),
            (NPCID.DD2Betsy, ProjectileID.DD2BetsyFlameBreath),
            (NPCID.HallowBoss, ProjectileID.FairyQueenSunDance),
            (NPCID.WallofFleshEye, ProjectileID.EyeLaser),
            (NPCID.PrimeLaser, ProjectileID.DeathLaser) })
        {
            Projectile p = Shot(type);
            Attach(p, Actor(NPCID.BlueSlime).GetSource_FromAI());
            Require(Hit(p) == 90, $"ordinary enemy using the same projectile {type}");
            Attach(p, Actor(shooter).GetSource_FromAI());
            Require(Hit(p) == 120 && Hit(p) == 120 && p.damage == 20, $"one multiplier for {type}");
            p.friendly = true;
            Require(Hit(p) == 90, "reflected");
        }
        Projectile laser = Shot(ProjectileID.DeathLaser);
        foreach (IEntitySource source in new[] { Actor(NPCID.BlueSlime).GetSource_FromAI(),
            Actor(NPCID.PrimeLaser).GetSource_FromAI("custom"), Main.player[1].GetSource_FromAI() })
        {
            Attach(laser, source);
            Require(Hit(laser) == 90, "unrelated source");
        }
        Require(!template.AppliesToEntity(Shot(ProjectileID.WoodenArrowFriendly), true) &&
            !template.AppliesToEntity(new Projectile { type = ProjectileID.Count, hostile = true }, true),
            "player and modded projectiles excluded");
        foreach (var (boss, carrier, child) in new[] {
            (NPCID.DukeFishron, ProjectileID.SharknadoBolt, ProjectileID.Cthulunado),
            (NPCID.CultistBoss, ProjectileID.CultistBossLightningOrb, ProjectileID.CultistBossLightningOrbArc),
            (NPCID.CultistBoss, ProjectileID.CultistBossIceMist, ProjectileID.CultistBossIceMist),
            (NPCID.LunarTowerVortex, ProjectileID.VortexVortexLightning, ProjectileID.VortexLightning) })
        {
            var parent = Shot(carrier);
            parent.damage = 0;
            var p = Shot(child);
            Attach(parent, Actor(NPCID.BlueSlime).GetSource_FromAI());
            Attach(p, parent.GetSource_FromThis());
            Require(Hit(p) == 90, "unmarked carrier");
            Attach(parent, Actor(boss).GetSource_FromAI());
            var server = Attach(p, parent.GetSource_FromThis());
            Require(Hit(p) == 120, "marked carrier " + carrier);
            using var wire = new MemoryStream();
            using var writer = new BinaryWriter(wire);
            var bits = new BitWriter();
            server.SendExtraAI(p, bits, writer);
            bits.Flush(writer);
            wire.Position = 0;
            Main.netMode = NetmodeID.MultiplayerClient;
            var client = Attach(p, parent.GetSource_FromThis());
            Require(Hit(p) == 90, "client waits for source bit");
            using var reader = new BinaryReader(wire);
            var flags = new BitReader(reader);
            client.ReceiveExtraAI(p, flags, reader);
            Require(Hit(p) == 120 && flags.BitsRead == 1 && flags.MaxBits == 1, "late join");
            Main.netMode = NetmodeID.Server;
        }
    }

    private static void Movement()
    {
        Main.maxTilesX = Main.maxTilesY = 128;
        var move = new NativeBossMovement();
        foreach (int type in new[] { NPCID.BlueSlime, NPCID.EaterofWorldsBody, NPCID.TheDestroyerTail,
            NPCID.WallofFleshEye, NPCID.MartianSaucerCannon, NPCID.MoonLordHead, NPCID.GolemHead })
            Require(!move.AppliesToEntity(Actor(type), true), "excluded movement " + type);
        foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
        foreach (int type in new[] { NPCID.KingSlime, NPCID.EyeofCthulhu, NPCID.EaterofWorldsHead,
            NPCID.BrainofCthulhu, NPCID.QueenBee, NPCID.SkeletronHead, NPCID.Deerclops, NPCID.WallofFlesh,
            NPCID.QueenSlimeBoss, NPCID.Retinazer, NPCID.Spazmatism, NPCID.TheDestroyer, NPCID.SkeletronPrime,
            NPCID.Plantera, NPCID.Golem, NPCID.DD2Betsy, NPCID.MartianSaucerCore, NPCID.DukeFishron,
            NPCID.HallowBoss, NPCID.MoonLordCore, NPCID.MoonLordFreeEye, NPCID.Pumpking, NPCID.PirateShip })
        {
            Main.netMode = mode;
            NPC npc = Actor(type);
            Require(move.AppliesToEntity(npc, true), "moving boss " + type);
            if (type == NPCID.Deerclops)
            {
                npc.velocity.Y = -12;
                move.AI(npc);
                Require(npc.position == new Vector2(161.5f, 160) && npc.velocity.Y == -12,
                    "Deerclops preserves its AI-driven jump");
                npc = Actor(type);
            }
            for (int i = 0; i < 60; i++)
            {
                move.AI(npc);
                npc.position += npc.velocity;
            }
            Require(npc.position.X == 850 && npc.velocity.X == 10, "constant speed " + type);
            npc.position.X = 16;
            npc.velocity.X = -10;
            move.AI(npc);
            Require(npc.position.X == 16, "world edge");
        }
        Main.netMode = NetmodeID.Server;
        NPC core = Main.npc[0] = Actor(NPCID.MoonLordCore);
        NPC hand = Actor(NPCID.MoonLordHand);
        hand.Center = core.Center + new Vector2(690, -100);
        move.AI(hand);
        Require(hand.Center.X - core.Center.X == 690, "hand cannot leave the arm's reach");
        hand.velocity.X = -10;
        move.AI(hand);
        Require(hand.Center.X - core.Center.X == 688.5f, "hand returns faster");
        NPC slime = Actor(NPCID.KingSlime);
        slime.noTileCollide = slime.noGravity = false;
        slime.velocity.Y = -12;
        if (Main.tile.Width == 0)
            typeof(Main).GetField("tile").SetValue(null, Activator.CreateInstance(typeof(Tilemap),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { (ushort)128, (ushort)128 }, null));
        Main.tileSolid[TileID.Stone] = true;
        Tile wall = Main.tile[11, 10];
        wall.TileType = TileID.Stone;
        wall.HasTile = true;
        move.AI(slime);
        Require(slime.position == new Vector2(160, 160), "wall blocks extra step");
        wall.HasTile = false;
        move.AI(slime);
        Require(slime.position == new Vector2(161.5f, 160), "jump height preserved");

        NPC boss = Main.npc[11] = Actor(NPCID.CultistBoss);
        boss.whoAmI = 11;
        boss.ai[1] = 16;
        foreach (int slot in new[] { 10, 12 })
        {
            NPC copy = Main.npc[slot] = Actor(NPCID.CultistBossClone);
            copy.whoAmI = slot;
            copy.ai[3] = 11;
        }
        CultistRework.SpeedFormation(boss);
        foreach (int slot in new[] { 10, 11, 12 })
        {
            NPC actor = Main.npc[slot];
            float origin = actor.position.X + (slot <= 11 ? actor.velocity.X : 0);
            Require(actor.ai[1] == 14 && actor.netUpdate && Math.Abs(actor.velocity.X * 7 - 80) < .001f &&
                origin == (slot <= 11 ? 170 : 160), "formation destination");
        }
    }
}
#endif
