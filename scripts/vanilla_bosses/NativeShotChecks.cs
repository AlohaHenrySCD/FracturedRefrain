#if TEST_WALL_SHOTS
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.Configs;
using FracturedRefrain.Common.VanillaBosses;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

internal static class NativeShotChecks
{
    private static void Require(bool ok, string step)
    {
        if (!ok) throw new Exception("Native projectile " + step);
    }

    private static Projectile Shot(int type) => new() {
        active = true, type = type, owner = 255, hostile = true, velocity = new Vector2(10, 0)
    };

    internal static void Run()
    {
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = 255;
        Main.dust[Main.maxDust] = new Dust(); // VanillaAI uses this dummy slot on dedicated servers.
        NPC boss = new() { active = true, type = NPCID.Retinazer, life = 100, lifeMax = 100 };
        var laser = Shot(ProjectileID.DeathLaser);
        var hook = new NativeBossProjectiles();
        var config = ModContent.GetInstance<FracturedRefrainServerConfig>();
        config.EnableVanillaBossRework = false;
        Require(!hook.AppliesToEntity(laser, false), "disabled");
        config.EnableVanillaBossRework = true;
        Require(hook.AppliesToEntity(laser, false), "enabled");
        foreach (int type in new[] { ProjectileID.FairyQueenSunDance, ProjectileID.PhantasmalDeathray,
            ProjectileID.DeerclopsIceSpike, ProjectileID.QueenSlimeSmash, ProjectileID.Sharknado,
            ProjectileID.DD2BetsyFlameBreath, ProjectileID.SaucerDeathray })
            Require(!hook.AppliesToEntity(Shot(type), false), "stationary attack " + type);

        hook.OnSpawn(laser, new NPC { active = true, type = NPCID.BlueSlime }.GetSource_FromAI());
        hook.OnSpawn(laser, boss.GetSource_FromAI("other mod"));
        hook.OnSpawn(laser, Main.player[1].GetSource_FromAI());
        laser.friendly = true;
        hook.OnSpawn(laser, boss.GetSource_FromAI());
        laser.friendly = false;
        Main.netMode = NetmodeID.MultiplayerClient;
        hook.OnSpawn(laser, boss.GetSource_FromAI());
        Require(laser.velocity.X == 10, "wrong shooter, context, friendly or peer");
        Main.netMode = NetmodeID.Server;
        hook.OnSpawn(laser, boss.GetSource_FromAI());
        hook.PreAI(laser);
        hook.PostAI(laser);
        Require(laser.velocity.X == 12, "laser exactly once");

        boss.type = NPCID.DD2Betsy;
        var fire = Shot(ProjectileID.DD2BetsyFireball);
        hook.OnSpawn(fire, boss.GetSource_FromAI());
        Require(fire.velocity.X == 12, "Betsy fireball");

        boss.type = NPCID.MartianSaucerCannon;
        var missile = Shot(ProjectileID.SaucerMissile);
        missile.aiStyle = ProjAIStyleID.MartianRocket;
        missile.velocity = new Vector2(8, 0);
        missile.ai[1] = 20;
        var tracking = new NativeBossProjectiles();
        tracking.OnSpawn(missile, boss.GetSource_FromAI());
        for (int i = 1; i <= 21; i++)
        {
            tracking.PreAI(missile);
            missile.VanillaAI();
            tracking.PostAI(missile);
            Require(Math.Abs(missile.velocity.X - (i <= 20 ? 9.6f : 14.4f)) < .001f, "missile lock " + i);
        }

        boss.type = NPCID.QueenBee;
        var sting = Shot(ProjectileID.QueenBeeStinger);
        Require(!hook.AppliesToEntity(sting, false), "stinger has a single hook");
        new QueenBeeVolley().OnSpawn(sting, boss.GetSource_FromAI());
        Require(sting.velocity.X == 12, "stinger");

        boss.type = NPCID.MoonLordFreeEye;
        var sphere = Shot(ProjectileID.PhantasmalSphere);
        var release = new NativeBossProjectiles();
        release.OnSpawn(sphere, boss.GetSource_FromAI());
        release.PostAI(sphere);
        Require(sphere.velocity.X == 10, "sphere held");
        sphere.ai[0] = -1;
        release.PostAI(sphere);
        Require(sphere.netUpdate && sphere.velocity.X == 12, "sphere release");
        sphere.netUpdate = false;
        release.PostAI(sphere);
        Require(!sphere.netUpdate && sphere.velocity.X == 12, "sphere extra update");

        boss.type = NPCID.CultistBoss;
        var orb = Shot(ProjectileID.CultistBossLightningOrb);
        var marker = new NativeBossProjectiles();
        typeof(GlobalProjectile).GetProperty("PerEntityIndex").SetValue(marker, (short)0);
        ContentInstance.Register(marker);
        typeof(Projectile).GetField("_globals", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(orb, new GlobalProjectile[] { marker });
        var arc = Shot(ProjectileID.CultistBossLightningOrbArc);
        hook.OnSpawn(arc, orb.GetSource_FromThis());
        Require(arc.velocity.X == 10, "unmarked orb");
        marker.OnSpawn(orb, boss.GetSource_FromAI());
        hook.OnSpawn(arc, orb.GetSource_FromThis());
        Require(orb.velocity.X == 10 && arc.velocity.X == 12, "lightning child");

        boss.type = NPCID.HallowBoss;
        var lance = Shot(ProjectileID.FairyQueenLance);
        lance.velocity = Vector2.Zero;
        lance.aiStyle = ProjAIStyleID.EtherealLance;
        var server = new NativeBossProjectiles();
        server.OnSpawn(lance, boss.GetSource_FromAI());
        for (int i = 1; i <= 65; i++)
        {
            server.PreAI(lance);
            lance.VanillaAI();
            server.PostAI(lance);
            Require(lance.velocity.X == (i < 60 ? 0 : 48), "lance tick " + i);
        }
        using var wire = new MemoryStream();
        using var writer = new BinaryWriter(wire);
        var bits = new BitWriter();
        server.SendExtraAI(lance, bits, writer);
        bits.Flush(writer);
        wire.Position = 0;
        Main.netMode = NetmodeID.MultiplayerClient;
        var client = new NativeBossProjectiles();
        var copy = Shot(lance.type);
        copy.aiStyle = lance.aiStyle;
        copy.velocity = lance.velocity;
        lance.ai.CopyTo(copy.ai, 0);
        using var reader = new BinaryReader(wire);
        var flags = new BitReader(reader);
        client.ReceiveExtraAI(copy, flags, reader);
        Require(flags.BitsRead == 1 && flags.MaxBits == 1, "one source bit");
        client.PreAI(copy);
        Require(copy.velocity.X == 40, "native speed on join");
        copy.VanillaAI();
        client.PostAI(copy);
        Require(copy.velocity == lance.velocity, "matched flight on join");
        Console.WriteLine("PASS: native sources, stationary exclusions, stinger, missile lock, sphere, lightning and synced lance.");
    }
}
#endif
