using System;
using System.IO;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

[AutoloadBossHead]
public sealed partial class ClockworkRabbitBoss : ModNPC
{
    private enum Beat { Arrive, WindUp, Move, Volley, Sweep, ChaseKey, Stalled, Leave }

    private const int Width = 104, Height = 140;
    private const int ContactWidth = 60, ContactHeight = 56;
    private const int ChaseDelay = 16, StallTime = 120;
    private const int NeedleDamage = 11, ButtonDamage = 13, DialDamage = 13, HandsDamage = 14;
    private static readonly Vector2 FootOffset = new(0, ContactHeight / 2);
    private static int nextEncounter;
    private readonly Vector2[] path = new Vector2[5];
    private Vector2 key;
    private bool overloaded;
    private int HopTime => overloaded ? 20 : 25;
    // Keep the spring exposed for the original three beats. Each hop ends with a planted pause.
    private int HopFlight => HopTime - 3;
    private int HopAge => Math.Max(0, Time - ChaseDelay);
    private int HopTick => HopAge % HopTime;
    private float HopProgress => Math.Min(1, HopTick / (float)HopFlight);
    private int ChaseTime => ChaseDelay + 3 * HopTime;
    private int VolleyTime => overloaded ? 24 : 30;
    internal bool SpringExposed => Chasing && Time >= 10;
    internal bool Chasing => State == Beat.ChaseKey && Time < ChaseTime;
    internal bool Fighting => State != Beat.Leave;

    // Path, key and warnings track the centre of the original contact box, not the taller body.
    private Vector2 ContactCenter => NPC.Bottom - FootOffset;
    private Rectangle ContactBox => new((int)NPC.Bottom.X - ContactWidth / 2,
        (int)NPC.Bottom.Y - ContactHeight, ContactWidth, ContactHeight);
    private Beat State => (Beat)(int)NPC.ai[0];
    private int Time => (int)NPC.ai[1];
    // +1..4 travel outward. -4..-1 visit exactly the same points in reverse.
    private int Step => (int)NPC.ai[2];
    private bool Rewinding => Step < 0;
    private int Segment => Math.Abs(Step);
    private bool Jumping => Segment >= 3;
    private bool StallActive => State == Beat.Stalled && Time < StallTime;
    private int WarnTime => Rewinding ? 32 : Jumping ? (overloaded ? 34 : 42) : (overloaded ? 38 : 48);
    private int MoveTime => Jumping ? (overloaded ? 33 : 42) : (overloaded ? 15 : 18);
    public override string LocalizationCategory => "ClockworkRabbit.NPCs";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            LoadCostume();
    }

    public override void SetDefaults()
    {
        NPC.width = Width;
        NPC.height = Height;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.lavaImmune = true;
        NPC.knockBackResist = 0;
        NPC.lifeMax = 5450;
        NPC.defense = 12;
        NPC.damage = 24;
        NPC.value = Item.buyPrice(gold: 2);
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        if (Main.netMode != NetmodeID.Server)
            Music = MusicID.Boss3; // FR-AUD-001
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry) =>
        bestiaryEntry.Info.AddRange([
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface,
            new FlavorTextBestiaryInfoElement("Mods.FracturedRefrain.ClockworkRabbit.Bestiary")
        ]);

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)(NPC.lifeMax * 0.72f * balance * bossAdjustment);

    public override void BossLoot(ref int potionType) => potionType = ItemID.LesserHealingPotion;
    public override void ModifyNPCLoot(NPCLoot npcLoot) => ClockworkRabbitLoot.Register(npcLoot);
    public override bool CheckActive() => false;

    public override bool CheckDead()
    {
        // A projectile can land after the last player leaves but before the next AI tick.
        // Keep normal client death prediction until the server confirms a retreat.
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (State != Beat.Leave && (!authority || FindTarget(NPC.target) >= 0))
            return true;

        NPC.life = 1;
        NPC.dontTakeDamage = true;
        if (authority)
        {
            if (State != Beat.Leave)
                Retreat();
            NPC.netUpdate = true;
        }
        return false;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (StallActive)
            modifiers.FinalDamage *= 1.35f;
    }

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        npcHitbox = ContactBox;
        return false;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        (State == Beat.Move && Time > 0 && Time < MoveTime ||
            Chasing && HopTick > 0 && HopTick < HopFlight) &&
        ContactBox.Intersects(target.Hitbox) &&
        !Collision.SolidCollision(ContactCenter - new Vector2(ContactWidth, ContactHeight) * 0.5f,
            ContactWidth, ContactHeight) &&
        Collision.CanHitLine(ContactCenter, 1, 1, target.Center, 1, 1);

    public override void SendExtraAI(BinaryWriter writer)
    {
        foreach (Vector2 point in path)
            writer.WriteVector2(point);
        writer.WriteVector2(key);
        writer.Write(overloaded);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        for (int i = 0; i < path.Length; i++)
            path[i] = reader.ReadVector2();
        key = reader.ReadVector2();
        overloaded = reader.ReadBoolean();
    }

    private static Vector2 ClampToWorld(Vector2 point) => Vector2.Clamp(point, new Vector2(160),
        new Vector2(Main.maxTilesX * 16 - 160, Main.maxTilesY * 16 - 160));

    // Prefer a clear footprint on the nearest floor or platform. No arena or tile edits required.
    internal static Vector2 FindLanding(Vector2 feet)
    {
        feet = ClampToWorld(feet);
        // If the whole neighbourhood is blocked, widen the search before accepting a low ceiling.
        return FindClearance(feet, Width, Height, 12, 8) ??
            FindClearance(feet, Width, Height, 24, 16) ??
            FindClearance(feet, ContactWidth, ContactHeight, 12, 8) ?? feet;
    }

    private static Vector2? FindClearance(Vector2 feet, int width, int height, int rows, int columns)
    {
        Vector2? open = null;
        for (int column = 0; column <= columns; column++)
        {
            float x = feet.X + AlternatingOffset(column) * 32;
            if (x < 160 || x > Main.maxTilesX * 16 - 160)
                continue;
            for (int row = 0; row <= 2 * rows; row++)
            {
                Vector2 p = new(x, MathF.Round(feet.Y / 16) * 16 + AlternatingOffset(row) * 16);
                if (p.Y < 160 || p.Y > Main.maxTilesY * 16 - 160 ||
                    Collision.SolidCollision(p - new Vector2(width / 2, height), width, height))
                    continue;
                open ??= p;
                if (HasSupport(p))
                    return p;
            }
        }
        return open;

        static int AlternatingOffset(int i) => (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
    }

    private static bool HasSupport(Vector2 feet)
    {
        if (Collision.SolidCollision(feet - new Vector2(12, 0), 24, 4, acceptTopSurfaces: true))
            return true;

        // SolidCollision only recognises frameY == 0 as a top surface. Platforms have multiple styles.
        int y = (int)feet.Y / 16;
        for (int x = (int)(feet.X - 12) / 16; x <= (int)(feet.X + 11) / 16; x++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasUnactuatedTile && TileID.Sets.Platforms[tile.TileType])
                return true;
        }
        return false;
    }

    private int FindTarget(int start)
    {
        if ((uint)start >= Main.maxPlayers)
            start = 0;
        for (int n = 0; n < Main.maxPlayers; n++)
        {
            Player p = Main.player[(start + n) % Main.maxPlayers];
            if (p.active && !p.dead && !p.ghost && ContactCenter.WithinRange(p.Center, 2800f))
                return p.whoAmI;
        }
        return -1;
    }

    private void Begin(Beat beat)
    {
        NPC.ai[0] = (int)beat;
        NPC.ai[1] = 0;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
    }

    private static Vector2 Approach(Vector2 start, Vector2 end, float limit) =>
        Vector2.DistanceSquared(start, end) <= limit * limit ? end : start + Vector2.Normalize(end - start) * limit;

    private void LockStep(int step)
    {
        NPC.ai[2] = step;
        if (step > 0)
        {
            if (step != 1)
            {
                int next = FindTarget(NPC.target + 1);
                if (next < 0)
                {
                    Retreat();
                    return;
                }
                NPC.target = next;
            }
            Player p = Main.player[NPC.target];
            if (step == 1)
                path[0] = ContactCenter;
            Vector2 start = path[step - 1];
            Vector2 aim = p.Bottom - FootOffset - start;
            if (Jumping)
            {
                path[step] = LandingNear(start, p.Bottom, 480);
            }
            else
            {
                Vector2 dir = aim.SafeNormalize(Vector2.UnitX * (p.direction == -1 ? -1 : 1));
                path[step] = ClampToWorld(start + dir * Math.Min(288f, aim.Length() + 96f));
            }
        }
        Begin(Beat.WindUp);
    }

    private Vector2 PositionAt(float t)
    {
        Vector2 start = path[Segment - 1], end = path[Segment];
        float u = Rewinding ? 1f - t : t;
        Vector2 p = Vector2.Lerp(start, end, u);
        if (Jumping)
            p.Y -= 4f * u * (1f - u) * Math.Min(176f, Math.Min(start.Y, end.Y) - 96f);
        return p;
    }

    private static Vector2 LandingNear(Vector2 start, Vector2 feet, float limit)
    {
        Vector2 desired = Approach(start + FootOffset, feet, limit);
        return FindLanding(desired) - FootOffset;
    }

    private Vector2 ChasePosition(float t) => Vector2.SmoothStep(path[0], key, t) -
        Vector2.UnitY * Math.Abs(MathF.Sin(t * MathHelper.Pi * 3)) * 48;

    private void BeginChase()
    {
        path[0] = ContactCenter;
        Player p = Main.player[NPC.target];
        float offset = p.Center.X > path[0].X ? 224 : -224;
        key = LandingNear(path[0], p.Bottom + Vector2.UnitX * offset, 640);
        NPC.ai[2] = 0;
        Begin(Beat.ChaseKey);
        int slot = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Center.Y,
            ModContent.NPCType<RabbitSpring>(), ai0: NPC.whoAmI, ai1: NPC.ai[3]);
        if (slot < Main.maxNPCs)
        {
            Main.npc[slot].Center = SpringPosition;
            Main.npc[slot].netUpdate = true;
        }
        else
            NextRound();
    }

    internal Vector2 SpringPosition
    {
        get
        {
            float t = MathHelper.Clamp(Time / (float)(ChaseTime - 10), 0, 1);
            Vector2 pos = Vector2.Lerp(path[0] - Vector2.UnitY * 68, key, t);
            pos.X += 72 * MathF.Sin(t * MathHelper.TwoPi * 2);
            pos.Y -= 112 * MathF.Abs(MathF.Sin(t * MathHelper.Pi * 3));
            return ClampToWorld(pos);
        }
    }

    internal void Deflect(Vector2 position)
    {
        if (!SpringExposed || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        key = position;
        Begin(Beat.Stalled);
    }

    private void NextRound()
    {
        int next = FindTarget(NPC.target + 1);
        if (next < 0)
        {
            Retreat();
            return;
        }
        NPC.target = next;
        LockStep(1);
    }

    private void Hazard(RabbitHazard.Mechanism shape, Vector2 origin, int damage)
    {
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, Vector2.Zero,
            ModContent.ProjectileType<RabbitHazard>(), damage, 0, Main.myPlayer, NPC.whoAmI, NPC.ai[3],
            (int)shape * RabbitHazard.Stride);
    }

    private void FinishStep()
    {
        if (Jumping && !Rewinding)
        {
            for (int i = -2; i <= 2; i++)
            {
                Vector2 velocity = -Vector2.UnitY.RotatedBy(i * 0.49f + (Step == 3 ? -0.13f : 0.13f)) * 7.5f;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), ContactCenter, RabbitButton.Launch(velocity),
                    ModContent.ProjectileType<RabbitButton>(), ButtonDamage, 0, Main.myPlayer, NPC.whoAmI, NPC.ai[3]);
            }
        }

        if (Step == 4)
            Begin(Beat.Volley);
        else if (Step == -1)
        {
            Hazard(RabbitHazard.Mechanism.Hands, NPC.Center, HandsDamage);
            Begin(Beat.Sweep);
        }
        else
            LockStep(Step + 1);
    }

    private void ClearEncounter()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is (RabbitButton or RabbitHazard) && p.ai[0] == NPC.whoAmI && p.ai[1] == NPC.ai[3])
                p.Kill();
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is RabbitSpring spring && n.ai[0] == NPC.whoAmI && n.ai[1] == NPC.ai[3])
                spring.Remove();
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            ClearEncounter();
            RabbitWorld.MarkDefeated();
        }
    }

    private void Retreat()
    {
        ClearEncounter();
        NPC.dontTakeDamage = true;
        Begin(Beat.Leave);
    }

    public override void AI()
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        NPC.velocity = Vector2.Zero;
        if (authority && State != Beat.Leave)
        {
            int target = FindTarget(NPC.target);
            if (target == -1)
                Retreat();
            else if (NPC.target != target)
            {
                NPC.target = target;
                NPC.netUpdate = true;
            }
        }

        // Change tempo only between moves so a jump never skips part of its arc.
        if (authority && !overloaded && NPC.life <= NPC.lifeMax / 2 &&
            (State == Beat.WindUp && Time == 0 || State is Beat.Volley or Beat.Stalled or Beat.Arrive))
        {
            overloaded = true;
            NPC.netUpdate = true;
        }
        NPC.dontTakeDamage = State == Beat.Leave;
        NPC.ai[1]++;
        if (Main.netMode != NetmodeID.Server)
            PlayCues();
        switch (State)
        {
            case Beat.Arrive:
                if (authority)
                {
                    nextEncounter = nextEncounter % 8_000_000 + 1;
                    NPC.ai[3] = nextEncounter;
                    LockStep(1);
                }
                break;
            case Beat.WindUp:
                if (authority && Rewinding && Time == WarnTime + MoveTime - RabbitHazard.DialWarning)
                    Hazard(RabbitHazard.Mechanism.Dial, PositionAt(1), DialDamage);
                if (authority && Time >= WarnTime)
                    Begin(Beat.Move);
                break;
            case Beat.Move:
                NPC.Bottom = PositionAt(Math.Min(Time / (float)MoveTime, 1)) + FootOffset;
                if (authority && Rewinding && Time == MoveTime - RabbitHazard.DialWarning)
                    Hazard(RabbitHazard.Mechanism.Dial, PositionAt(1), DialDamage);
                if (authority && !Jumping && !Rewinding && (Time == MoveTime / 3 || Time == MoveTime * 2 / 3))
                    Hazard(RabbitHazard.Mechanism.Needle, ContactCenter, NeedleDamage);
                if (authority && Time >= MoveTime)
                    FinishStep();
                break;
            case Beat.Volley:
                if (authority && Time >= VolleyTime)
                {
                    if (overloaded)
                        LockStep(-4);
                    else
                        BeginChase();
                }
                break;
            case Beat.Sweep:
                if (authority && Time >= RabbitHazard.SweepDuration)
                    BeginChase();
                break;
            case Beat.ChaseKey:
                int hop = HopAge / HopTime;
                NPC.Bottom = ChasePosition(Math.Min(1, (hop + HopProgress) / 3)) + FootOffset;
                if (authority && Time >= ChaseTime)
                    NextRound();
                break;
            case Beat.Stalled:
                if (authority && Time >= StallTime)
                    NextRound();
                break;
            case Beat.Leave:
                NPC.velocity = -Vector2.UnitY * 4;
                if (authority && Time >= 90)
                {
                    NPC.active = false;
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                }
                break;
        }
    }
}
