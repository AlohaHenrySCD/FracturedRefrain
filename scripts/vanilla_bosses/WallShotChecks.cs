using System;
using System.IO;
using FracturedRefrain.Common.Configs;
using FracturedRefrain.Common.VanillaBosses;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

// With the offline SDK, exercise real projectile hooks without starting the game.
internal static class WallShotChecks
{
    internal static void Run()
    {
        Terraria.Program.SavePath = AppContext.BaseDirectory;
        Main.dedServ = Main.gameMenu = true;
        Main.rand = new Terraria.Utilities.UnifiedRandom(900);
        Lang.InitializeLegacyLocalization();
        ContentInstance.Register(new FracturedRefrainServerConfig());
        foreach (int dir in new[] { -1, 1 })
        {
            Verify<WallVolley>(dir, 30);
            Verify<SlagWave>(dir, 30);
            Verify<WallSweep>(dir, 36);
        }
        Console.WriteLine("PASS: Wall warnings, launch, ExtraAI round trips, wipe and cleanup in both directions.");
    }

    internal static T Create<T>(NPC source, int parameter = 0) where T : BossShot, new()
    {
        T shot = new();
        Projectile p = new() { active = true, owner = 255 };
        typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(shot, p);
        shot.SetDefaults();
        p.ai[0] = source.whoAmI;
        p.ai[2] = parameter;
        p.Center = new Vector2(1400, 200);
        p.velocity = new Vector2(10 * source.direction, 0);
        shot.OnSpawn(source.GetSource_FromAI());
        return shot;
    }

    private static void Verify<T>(int dir, int warning) where T : BossShot, new()
    {
        void Require(bool ok, string step)
        {
            if (!ok) throw new Exception($"{typeof(T).Name} direction {dir}: {step}");
        }

        Main.netMode = NetmodeID.Server;
        Main.wofNPCIndex = 7;
        NPC mouth = Main.npc[7] = new NPC {
            type = NPCID.WallofFlesh, whoAmI = 7, active = true, life = 300, lifeMax = 25200, target = 1,
            width = 120, direction = dir, velocity = new Vector2(dir * 9, 0), Center = new Vector2(1000, 400)
        };
        NPC eye = Main.npc[8] = new NPC {
            type = NPCID.WallofFleshEye, whoAmI = 8, realLife = 7, active = true, life = 300,
            width = 120, direction = dir, Center = new Vector2(1000, 100)
        };
        Player player = Main.player[1] = new Player {
            active = true, dead = false, gross = true, Center = new Vector2(1000 + dir * 800, 300)
        };
        NPC source = typeof(T) == typeof(SlagWave) ? mouth : eye;
        T shot = Create<T>(source);
        Projectile p = shot.Projectile;
        for (int i = 0; i < warning; i++)
        {
            mouth.position.X += dir * 9;
            eye.position.X += dir * 9;
            shot.AI();
            Require(p.active && shot.CanDamage() == false, "safe warning");
            BossDrawChecks.Verify(shot);
            if (shot is AdvancingWallShot)
                Require((p.Center.X - source.Center.X) * dir == 72, "moving warning");
        }
        Vector2 preview = shot.DrawPosition(1);
        shot.AI();
        Require(p.Center == preview, "launch follows preview");
        Require(p.netUpdate && shot.CanDamage() == null, "launch");
        BossDrawChecks.Verify(shot);
        if (shot is AdvancingWallShot)
            Require(p.velocity.X * dir == 19 && Math.Abs((p.Center.X - source.Center.X) * dir - 94.8f) < .001f,
                "front plus accelerated launch");

        using var wire = new MemoryStream();
        shot.SendExtraAI(new BinaryWriter(wire));
        Require(wire.Length == 8, "extra length");
        wire.Position = 0;
        Main.netMode = NetmodeID.MultiplayerClient;
        T client = Create<T>(source);
        p.ai.CopyTo(client.Projectile.ai, 0);
        client.Projectile.velocity = p.velocity;
        client.ReceiveExtraAI(new BinaryReader(wire));
        client.AI();
        Require(wire.Position == 8 && client.Projectile.Center == p.Center && client.CanDamage() == null, "join");
        BossDrawChecks.Replay(client);
        player.dead = true;
        Require(client.CanDamage() == false, "wipe");
        BossDrawChecks.Verify(client, false);
        player.dead = false;
        mouth.localAI[1] = 1f / 180;
        Require(client.CanDamage() == false, "retreat");
        Main.netMode = NetmodeID.Server;
        shot.AI();
        Require(!p.active, "cleanup");
    }
}
