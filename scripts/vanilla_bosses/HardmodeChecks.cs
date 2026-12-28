#if TEST_WALL_SHOTS
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.VanillaBosses;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

internal static class HardmodeChecks
{
    private static void Require(bool value, string message)
    {
        if (!value)
            throw new Exception(message);
    }

    private static NPC Actor(int type, int slot) => Main.npc[slot] = new NPC {
        type = type, whoAmI = slot, active = true, life = 100, lifeMax = 100, target = 1,
        direction = 1, timeLeft = 750, Center = new Vector2(1400, 200)
    };

    internal static void Run()
    {
        Main.netMode = NetmodeID.Server;
        Main.dayTime = false;
        for (int i = 0; i < Main.maxNPCs; i++)
            Main.npc[i] = new NPC();
        Player inactive = new() { active = false };
        for (int i = 0; i < Main.maxPlayers; i++)
            Main.player[i] = inactive;
        Main.player[1] = new Player { active = true, statLife = 500, whoAmI = 1, Center = new Vector2(1500, 300) };
        Health();
        EarlyFlights();

        NPC root = Actor(NPCID.TheDestroyer, 0);
        NPC part = Actor(NPCID.TheDestroyerBody, 2);
        part.realLife = 0;
        Require(DestroyerRework.Head(part) == root, "head slot zero");
        part.realLife = Main.maxNPCs;
        Require(DestroyerRework.Head(part) == null, "invalid realLife");
        part.realLife = 0;
        ReuseHead(root, part);
        ProbeRanks(root, part);
        DelayedProbe(root);
        Verify<SegmentLaser>(root, 30, part);
        NPC singleProbe = Actor(NPCID.Probe, 2);
        Initialize(singleProbe, new ProbeFormation());
        Verify<ProbeSweep>(root, 36, singleProbe);
        Verify<DrillRush>(root, 36, harmless: true);
        Verify<TwinSniper>(Actor(NPCID.Retinazer, 0), 33);
        root = Actor(NPCID.Spazmatism, 0);
        Verify<FlameRush>(root, 30, harmless: true);
        Verify<CursedPillar>(root, 48, parameter: 3);
        root = Actor(NPCID.SkeletronPrime, 0);
        Verify<PrimeLaser>(root, 30, Actor(NPCID.PrimeLaser, 2));
        Verify<PrimeBlade>(root, 30, Actor(NPCID.PrimeSaw, 2));
        root = Actor(NPCID.Plantera, 0);
        DelayedRush<PlanteraBite>(root, root);
        Verify<PetalShot>(root, 30);
        Verify<ThornBall>(root, 36);
        Verify<SpiralSpore>(root, 30, parameter: 1);
        Verify<PlanteraBite>(root, 30, harmless: true);
        NPC.golemBoss = 0;
        root = Actor(NPCID.Golem, 0);
        Verify<TempleColumn>(root, 36);
        Verify<TempleSweep>(root, 39, Actor(NPCID.GolemHeadFree, 2));
        Verify<TempleQuake>(root, 30);
        part = Actor(NPCID.GolemFistLeft, 2);
        DelayedRush<TempleSwing>(root, part);
        Actor(NPCID.GolemFistRight, 3);
        Verify<TempleSwing>(root, 30, part, harmless: true);
        Verify<ClapWave>(root, 54, part);
        var clap = WallShotChecks.Create<ClapWave>(root, 2);
        Main.npc[3].active = false;
        clap.AI();
        Require(!clap.Projectile.active, "clap cancelled on right fist death");
        var golem = new GolemRework();
        using var stream = new MemoryStream();
        golem.SendExtraAI(root, null, new BinaryWriter(stream));
        stream.Position = 0;
        golem.ReceiveExtraAI(root, null, new BinaryReader(stream));
        Require(stream.Position == 5 && stream.Length == 5, "Golem ExtraAI");
        PerchAndRetarget(root);
        root = Actor(NPCID.CultistBoss, 0);
        Verify<FrostSplit>(root, 30);
        Verify<HuntingFlame>(root, 46, parameter: 2);
        Verify<CrossArc>(root, 36);
        Verify<StarCross>(root, 36);
        root = Actor(NPCID.MoonLordCore, 0);
        part = Actor(NPCID.MoonLordFreeEye, 2);
        part.ai[0] = 4;
        part.ai[1] = 785 + 144;
        Require(MoonEye.AttackTick(part, root) == 144, "free eye 36 ticks to deathray");
        Verify<DeathrayCue>(root, 36, part, harmless: true);
        CheckPursuit(root);
        RetreatChecks();
        Console.WriteLine("PASS: tML ScaleStats, 22 warnings, launch/late join, wipe, orphan, slot reuse, delayed rush and retreat.");
    }

    // After 20 real ticks the shot must reach tick 24 of its original curve.
    private static void EarlyFlights()
    {
        void Check<T>(int source, int warning, Vector2 aim, Vector2 expected) where T : BossShot, new()
        {
            T shot = WallShotChecks.Create<T>(Actor(source, 0));
            Projectile p = shot.Projectile;
            p.velocity = aim;
            Vector2 preview = shot.DrawPosition(20);
            for (int i = 0; i < warning; i++)
            {
                shot.AI();
                Require(shot.CanDamage() == false && p.Center == shot.DrawOrigin, $"{typeof(T).Name} windup");
            }
            for (int i = 0; i < 20; i++)
            {
                shot.AI();
                Require(shot.CanDamage() == null, $"{typeof(T).Name} active");
            }
            Require(p.Center == preview && Vector2.Distance(p.Center, shot.DrawOrigin + expected) < .001f,
                $"{typeof(T).Name} trajectory");
            if (shot is BrainPhantom)
            {
                Require(shot.DrawPreview == 40 && shot.DrawPosition(40) == shot.DrawOrigin + aim * 48,
                    "phantom retains crossing and endpoint");
                p.ai[1] = warning + 40;
                shot.AI();
                Require(!p.active, "phantom stops at original endpoint");
            }
        }
        Check<GelWave>(NPCID.KingSlime, 30, new(6, 0), new(144, -10 * MathF.Abs(MathF.Sin(24 * .14f))));
        Check<GelWave>(NPCID.KingSlime, 30, new(0, -7), new(0, -124.8f));
        Check<BloodFang>(NPCID.EyeofCthulhu, 30, new(10, 0), new(240, 6.912f));
        Check<CorruptSpit>(NPCID.EaterofWorldsHead, 30, new(3.8f, -5.4f), new(91.2f, -80.64f));
        Check<BrainPhantom>(NPCID.BrainofCthulhu, 36, new(-10, 7), new(-240, 168));
        Check<StaggeredStinger>(NPCID.QueenBee, 42, new(10, 0), new(240, 0));
        Check<SpiralBone>(NPCID.SkeletronHead, 30, Vector2.UnitX, Vector2.UnitX.RotatedBy(.288f) * 96);
        Console.WriteLine("PASS: early flight previews, gravity, spiral, delayed stinger and phantom endpoint.");
    }

    // The offline SDK has no loaded mod. Bind one global slot per NPC type.
    private static void Register(GlobalNPC template)
    {
        typeof(GlobalNPC).GetProperty("PerEntityIndex").SetValue(template, (short)0);
        ContentInstance.Register(template);
    }

    private static void Initialize(NPC npc, GlobalNPC instance)
    {
        instance.SetDefaults(npc);
        typeof(NPC).GetField("_globals", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(npc, new GlobalNPC[] { instance });
    }

    private static void ReuseHead(NPC head, NPC body)
    {
        Register(new DestroyerRework());
        var hit = new DestroyerPiercing();
        var projectile = new Projectile { friendly = true };
        float Scale(NPC npc)
        {
            var modifiers = new NPC.HitModifiers();
            hit.ModifyHitNPC(projectile, npc, ref modifiers);
            return modifiers.FinalDamage.ApplyTo(1);
        }
        Initialize(head, new DestroyerRework());
        Initialize(body, new DestroyerRework());
        Require(Scale(head) == 1 && Scale(body) == .6f, "first worm");
        Initialize(head, new DestroyerRework());
        Initialize(body, new DestroyerRework());
        Require(DestroyerRework.Head(body) == head && Scale(body) == 1 && Scale(head) == .6f,
            "same NPC objects, independent 15-tick histories");
    }

    private static void ProbeRanks(NPC head, NPC body)
    {
        Register(new ProbeFormation());
        var controller = head.GetGlobalNPC<DestroyerRework>();
        NPC Spawn(int slot, bool reuse = false)
        {
            NPC probe = reuse ? Main.npc[slot] : Actor(NPCID.Probe, slot);
            probe.active = true;
            probe.life = 100;
            var hook = new ProbeFormation();
            Initialize(probe, hook);
            hook.OnSpawn(probe, body.GetSource_FromAI());
            return probe;
        }
        void SetRound(byte tick)
        {
            using var timer = new BinaryReader(new MemoryStream(new byte[] { tick, 0, 0 }));
            controller.ReceiveExtraAI(head, null, timer);
        }
        void Check(int slot, bool held)
        {
            NPC probe = Main.npc[slot];
            foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
            {
                Main.netMode = mode;
                probe.localAI[0] = 75;
                probe.velocity = Vector2.UnitX;
                bool vanilla = probe.GetGlobalNPC<ProbeFormation>().PreAI(probe);
                Require(vanilla == !held, $"probe {slot}, peer {mode}, round {controller.Round}");
                bool stop = held && mode == NetmodeID.Server;
                Require(probe.velocity == (stop ? Vector2.Zero : Vector2.UnitX) &&
                    probe.localAI[0] == (stop ? 0 : 75), $"probe {slot} steering and vanilla laser");
            }
            Main.netMode = NetmodeID.Server;
        }
        for (int i = 3; i <= 7; i++)
            Spawn(i);
        SetRound(154);
        var shots = new ProbeSweep[4];
        int count = 0;
        foreach (NPC probe in ProbeFormation.SelectVolley(controller))
        {
            Require(probe.whoAmI == count + 3, "initial probe order");
            var sweep = WallShotChecks.Create<ProbeSweep>(head, probe.whoAmI);
            typeof(Projectile).GetProperty(nameof(Projectile.ModProjectile)).SetValue(sweep.Projectile, sweep);
            shots[count++] = sweep;
        }
        Require(count == 4, "only four actual warnings");
        SetRound(155);
        for (int i = 3; i <= 7; i++)
            Check(i, i < 7);

        SetRound(160);
        foreach (var sweep in shots)
            sweep.Projectile.ai[1] = 6;
        Spawn(1);
        Check(1, false);
        Check(6, true); // a new lower slot cannot bump the fourth member
        Main.npc[1].active = false;
        Main.npc[3].life = 0;
        shots[0].AI();
        Require(!shots[0].Projectile.active, "dead probe cancels its warning");
        Check(7, false); // no promotion when the first member dies
        Check(6, true);

        Spawn(4, reuse: true);
        Check(4, false);
        shots[1].AI();
        Require(!shots[1].Projectile.active, "same probe object, new spawn");
        Spawn(5);
        Check(5, false);
        shots[2].AI();
        Require(!shots[2].Projectile.active, "replacement in the same probe slot");

        SetRound(190);
        shots[3].Projectile.ai[1] = 36;
        Check(6, true);
        Check(7, false);
        shots[3].AI();
        Check(6, false); // launch releases even if the head's timer stalls
        SetRound(191);
        Require(Main.npc[6].GetGlobalNPC<ProbeFormation>().PreAI(Main.npc[6]), "normal flight after warning");
        shots[3].Projectile.active = false;
        for (int i = 3; i <= 7; i++)
            Main.npc[i].active = false;
        Console.WriteLine("PASS: probe locks on both peers, low-slot insertion, death without promotion and slot reuse.");
    }

    private static void DelayedProbe(NPC head)
    {
        NPC probe = Actor(NPCID.Probe, 8);
        Initialize(probe, new ProbeFormation());
        var server = WallShotChecks.Create<ProbeSweep>(head, probe.whoAmI);
        using var wire = new MemoryStream();
        server.SendExtraAI(new BinaryWriter(wire));
        Require(wire.Length == 8, "probe warning keeps the existing wire format");

        Main.netMode = NetmodeID.MultiplayerClient;
        Initialize(probe, new ProbeFormation()); // client has no server-side formation state
        bool Flying() => probe.GetGlobalNPC<ProbeFormation>().PreAI(probe);
        void Sync(ProbeSweep client, int age)
        {
            wire.Position = 0;
            server.Projectile.ai.CopyTo(client.Projectile.ai, 0);
            client.Projectile.ai[1] = age;
            client.ReceiveExtraAI(new BinaryReader(wire));
            Require(wire.Position == wire.Length, "probe warning consumed");
        }
        ProbeSweep Receive(int age = 6)
        {
            // The replica learns its probe slot only from SyncProjectile.
            var client = WallShotChecks.Create<ProbeSweep>(head, -1);
            typeof(Projectile).GetProperty(nameof(Projectile.ModProjectile)).SetValue(client.Projectile, client);
            Sync(client, age);
            return client;
        }

        var delayed = Receive();
        Require(!Flying() && delayed.CanDamage() == false, "client locks on first warning update");
        Delay(delayed, 30);
        Require(!Flying(), "last warning tick");
        Delay(delayed, 31);
        Require(Flying() && delayed.CanDamage() == false, "no extended hover or predicted damage");
        Sync(delayed, 37);
        Require(Flying() && delayed.CanDamage() == null, "late launch arms only the beam");

        var stale = Receive();
        Require(!Flying(), "new warning");
        Initialize(probe, new ProbeFormation());
        Require(Flying(), "reinitialized probe does not inherit a warning");
        var current = Receive();
        Sync(stale, 37);
        Require(stale.CanDamage() == false && !Flying(), "stale launch cannot hit or displace the new lock");
        var live = Receive(37);
        Require(live.CanDamage() == null && !Flying(), "late join to live beam preserves current warning");
        Initialize(head, new DestroyerRework());
        Sync(current, 37);
        Require(Flying() && current.CanDamage() == false, "reinitialized head invalidates a late launch");

        var replaced = Receive();
        Require(!Flying(), "lock before projectile reuse");
        typeof(Projectile).GetProperty(nameof(Projectile.ModProjectile)).SetValue(replaced.Projectile, null);
        Require(Flying(), "reused projectile slot releases the probe");
        probe.active = false;
        Main.netMode = NetmodeID.Server;
        Console.WriteLine("PASS: client probe warning expiry, late launch, NPC and projectile slot reuse.");
    }

    private static void Delay(BossShot marker, ulong ticks) =>
        typeof(BossShot).GetField("receivedAt", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(marker, unchecked(Main.GameUpdateCount - ticks));

    private static void DelayedRush<T>(NPC root, NPC actor) where T : RushPath, new()
    {
        var movement = new RushMovement();
        var marker = WallShotChecks.Create<T>(root, actor.whoAmI);
        var p = marker.Projectile;
        typeof(Projectile).GetProperty(nameof(Projectile.ModProjectile)).SetValue(p, marker);
        Main.projectile[0] = p;
        int cooldown = 0;
        bool Contact() => movement.CanHitPlayer(actor, Main.player[1], ref cooldown);
        Main.netMode = NetmodeID.MultiplayerClient;
        int plant = NPC.plantBoss;
        actor.noTileCollide = actor.netUpdate = false;
        actor.velocity = new Vector2(4, 3);
        p.ai[1] = 29;
        // Advance only the receive clock, leaving the launch packet in flight.
        Delay(marker, 1);
        Require(!movement.PreAI(actor) && !Contact(), "last safe windup frame");
        actor.position.X += 10;
        Require(Contact(), "SyncNPC launch precedes marker update");
        actor.position.X -= 10;
        Delay(marker, 2);
        marker.AI();
        Require(Contact() && marker.CanDamage() == false && !movement.PreAI(actor),
            "delayed marker cannot prolong contact immunity");
        p.ai[1] = 31;
        Delay(marker, 0);
        Require(!movement.PreAI(actor) && Contact() && actor.velocity == new Vector2(4, 3) &&
            !actor.noTileCollide && !actor.netUpdate && NPC.plantBoss == plant, "client cannot steer");
        Delay(marker, 24);
        Require(!marker.Controls(actor), "client releases expired path");
        Main.netMode = NetmodeID.Server;
        Require(!movement.PreAI(actor) && actor.netUpdate && actor.velocity != new Vector2(4, 3) &&
            (actor == root ? NPC.plantBoss == actor.whoAmI : actor.noTileCollide), "authority steers");
        NPC.plantBoss = plant;
        p.active = false;
    }

    private static void PerchAndRetarget(NPC root)
    {
        Main.npc[2].active = false;
        var fight = new GolemRework();
        Player second = Main.player[2] = new Player {
            active = true, whoAmI = 2, statLife = 500, Center = root.Center - Vector2.UnitY * 200
        };
        for (int i = 0; i < 119; i++)
            fight.PostAI(root);
        using var data = new MemoryStream();
        fight.SendExtraAI(root, null, new BinaryWriter(data));
        Require(data.ToArray()[2] == 119 && data.ToArray()[3] == 2, "perched non-target");
        var copy = new GolemRework();
        data.Position = 0;
        copy.ReceiveExtraAI(root, null, new BinaryReader(data));
        second.dead = true;
        Main.player[1].Center = second.Center;
        copy.PostAI(root);
        data.Position = 0;
        copy.SendExtraAI(root, null, new BinaryWriter(data));
        Require(data.ToArray()[2] == 1 && data.ToArray()[3] == 1, "no inherited perch timer");
        second.active = false;
        Main.player[1].Center = root.Center + new Vector2(100, 100);
    }

    private static void CheckPursuit(NPC root)
    {
        var fight = new MoonLordRework();
        var p = Main.player[1];
        root.ai[0] = 1;
        Actor(NPCID.MoonLordFreeEye, 3);
        p.Center = root.Center + Vector2.UnitX * 1200;
        p.velocity = Vector2.UnitX * 12;
        for (int i = 0; i < 90; i++)
            fight.PostAI(root);
        Require(root.velocity == Vector2.Zero, "two eyes cannot trigger pursuit");
        Actor(NPCID.MoonLordFreeEye, 4);
        for (int i = 0; i < 59; i++)
            fight.PostAI(root);
        p.Center = root.Center - Vector2.UnitX * 1200;
        p.velocity = -p.velocity;
        for (int i = 0; i < 59; i++)
            fight.PostAI(root);
        Require(root.velocity == Vector2.Zero, "reversal resets pursuit");
        fight.PostAI(root);
        Require(root.velocity.X < 0, "pursuit on tick 60");
        p.Center = root.Center;
        p.velocity = Vector2.Zero;
    }

    private static void RetreatChecks()
    {
        NPC boss = Actor(NPCID.Retinazer, 0);
        var sniper = WallShotChecks.Create<TwinSniper>(boss);
        Main.dayTime = true;
        sniper.AI();
        Require(!sniper.Projectile.active, "dawn");
        Main.dayTime = false;
        boss = Actor(NPCID.SkeletronPrime, 0);
        boss.ai[1] = 3;
        Require(!HardmodeShot.Fighting(boss), "Prime retreat");
        boss = Actor(NPCID.CultistBoss, 0);
        boss.ai[0] = 5;
        Require(!HardmodeShot.Fighting(boss), "ritual clear");
        boss = Actor(NPCID.MoonLordCore, 0);
        foreach (int state in new[] { -2, -1, 2, 3 })
        {
            boss.ai[0] = state;
            Require(!HardmodeShot.Fighting(boss), "Moon Lord arrival, teleport, death or retreat");
        }
    }

    private static void Verify<T>(NPC boss, int warning, NPC part = null, bool harmless = false, int parameter = 0)
        where T : HardmodeShot, new()
    {
        void Check(bool value, string message) => Require(value, typeof(T).Name + " " + message);
        T Make() => WallShotChecks.Create<T>(boss, part?.whoAmI ?? parameter);
        var shot = Make();
        for (int i = 0; i < warning; i++)
        {
            shot.AI();
            Check(shot.Projectile.active && shot.CanDamage() == false, "warning");
            BossDrawChecks.Verify(shot);
        }
        if (shot is RushPath rush)
        {
            int arrival = rush is DrillRush ? 28 : 21;
            Check(rush.DrawPosition(arrival) == rush.DrawPosition(rush.DrawPreview) &&
                rush.DrawPosition(arrival - 1) != rush.DrawPosition(arrival), "faster rush, no overshoot");
            Check(Vector2.Distance(rush.DrawPosition(rush.DrawPreview),
                rush.DrawOrigin + rush.DrawAim * rush.DrawPreview) < .001f, "NPC dash range");
        }
        var pending = Make();
        Main.player[1].dead = true;
        pending.AI();
        Check(!pending.Projectile.active, "wipe before launch");
        Main.player[1].dead = false;
        shot.AI();
        Check(harmless ? shot.CanDamage() == false : shot.CanDamage() == null, "launch");
        var hit = new Player.HurtModifiers();
        shot.ModifyHitPlayer(Main.player[1], ref hit);
        Check(hit.GetDamage(120, 30, 1) == (harmless ? 90 : 120), "one damage bonus before defense");
        BossDrawChecks.Verify(shot, shot is not DeathrayCue);
        if (!harmless)
        {
            using var wire = new MemoryStream();
            shot.SendExtraAI(new BinaryWriter(wire));
            wire.Position = 0;
            Main.netMode = NetmodeID.MultiplayerClient;
            var client = Make();
            shot.Projectile.ai.CopyTo(client.Projectile.ai, 0);
            client.Projectile.velocity = shot.Projectile.velocity;
            client.ReceiveExtraAI(new BinaryReader(wire));
            client.AI();
            Check(wire.Position == 8 && wire.Length == 8 && client.CanDamage() == null &&
                client.Projectile.Center == shot.Projectile.Center, "late join");
            BossDrawChecks.Replay(client);
            if (client is WarningBeam beam)
            {
                float length = client is StarCross ? 20 : 10;
                Check(Math.Abs(Vector2.Distance(beam.DrawStart, beam.DrawTip) - length) < .001f, "beam range");
            }
            else
            {
                Delay(client, 19);
                client.AI();
                Vector2 aim = shot.DrawAim;
                Vector2 travel = shot switch
                {
                    ThornBall => aim * 24 + Vector2.UnitY * 20.736f,
                    SpiralSpore or FrostSplit => aim.RotatedBy(.216f) * 24,
                    HuntingFlame => aim.RotatedBy(.184f) * 33.792f,
                    _ => aim * 24
                };
                Check(Vector2.Distance(client.Projectile.Center, shot.DrawOrigin + travel) < .001f &&
                    client.Projectile.Center == shot.DrawPosition(20), "client flight and preview");
            }
            Main.player[1].dead = true;
            Check(client.CanDamage() == false, "client wipe");
            BossDrawChecks.Verify(client, false);
            Main.netMode = NetmodeID.Server;
            shot.AI();
            Check(!shot.Projectile.active, "server wipe");
            Main.player[1].dead = false;
        }
        if (part != null)
        {
            var orphan = Make();
            part.active = false;
            orphan.AI();
            Check(!orphan.Projectile.active, "limb death");
            part.active = true;
            var replaced = Make();
            Actor(part.type, part.whoAmI);
            replaced.AI();
            Check(!replaced.Projectile.active, "reused limb slot");
            Main.npc[part.whoAmI] = part;
        }
        var stale = Make();
        Actor(boss.type, boss.whoAmI);
        stale.AI();
        Check(!stale.Projectile.active, "reused root slot");
        Main.npc[boss.whoAmI] = boss;
    }

    private static void Health()
    {
        foreach (int players in new[] { 1, 2 })
        {
            int Life(int type, GlobalNPC hook = null)
            {
                hook ??= new HardmodeParts();
                bool moon = type is NPCID.MoonLordCore or NPCID.MoonLordHead or NPCID.MoonLordHand;
                var npc = new NPC { type = type, damage = moon ? 0 : 50 };
                Require(hook.AppliesToEntity(npc, true), $"missing {type}");
                hook.SetDefaults(npc);
                npc.ScaleStats(players, GameModeData.MasterMode, 1f);
                return npc.lifeMax;
            }
            void Check(int actual, int solo, int duo) =>
                Require(actual == (players == 1 ? solo : duo), $"tML {players}p {actual} expected {solo}/{duo}");
            Check(Life(NPCID.KingSlime, new KingSlimeRework()), 5040, 6805);
            Check(Life(NPCID.EyeofCthulhu, new EyeRework()), 6242, 8426);
            foreach (int type in new[] { NPCID.EaterofWorldsHead, NPCID.EaterofWorldsBody, NPCID.EaterofWorldsTail })
                Check(Life(type, new EaterRework()), 342, 462);
            Check(Life(NPCID.BrainofCthulhu, new BrainRework()), 6240, 8424);
            Check(Life(NPCID.QueenBee, new QueenBeeRework()), 9360, 12636);
            Check(Life(NPCID.Deerclops), 18207, 24579);
            Check(Life(NPCID.SkeletronHead, new SkeletronRework()), 14999, 20248);
            foreach (int type in new[] { NPCID.WallofFlesh, NPCID.WallofFleshEye })
                Check(Life(type, new WallRework()), 25200, 34020);
            Check(Life(NPCID.QueenSlimeBoss), 48001, 64801);
            foreach (int type in new[] { NPCID.TheDestroyer, NPCID.TheDestroyerBody, NPCID.TheDestroyerTail })
                Check(Life(type, new DestroyerRework()), 198001, 267301);
            Check(Life(NPCID.Retinazer, new RetinazerRework()) + Life(NPCID.Spazmatism, new SpazmatismRework()), 105599, 142560);
            Check(Life(NPCID.SkeletronPrime, new PrimeRework()), 76800, 103680);
            Check(Life(NPCID.Plantera, new PlanteraRework()), 97200, 131220);
            int body = Life(NPCID.Golem, new GolemRework());
            Check(body, 66002, 89103);
            Check(body + Life(NPCID.GolemHead) + Life(NPCID.GolemFistLeft) + Life(NPCID.GolemFistRight), 150000, 202501);
            Check(Life(NPCID.DD2Betsy), 114750, 154912);
            Check(Life(NPCID.MartianSaucerCore), 36000, 36000);
            Check(Life(NPCID.MartianSaucerTurret), 18000, 18000);
            Check(Life(NPCID.MartianSaucerCannon), 12600, 12600);
            Require(!new HardmodeParts().AppliesToEntity(new NPC { type = NPCID.MartianSaucer }, true),
                "invulnerable hull excluded");
            Check(Life(NPCID.DukeFishron), 105599, 142559);
            Check(Life(NPCID.HallowBoss), 158400, 213841);
            Check(Life(NPCID.CultistBoss, new CultistRework()), 101999, 137699);
            Check(Life(NPCID.MoonLordCore, new MoonLordRework()) + Life(NPCID.MoonLordHead) + 2 * Life(NPCID.MoonLordHand),
                353999, 477899);
        }
    }
}
#endif
