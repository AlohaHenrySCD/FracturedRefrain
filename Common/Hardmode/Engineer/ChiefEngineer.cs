using System;
using System.IO;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public abstract class EngineerPart : ModNPC
{
    public override string LocalizationCategory => "Engineer.NPCs";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = EngineerCycle.Scale(NPC.lifeMax, balance, bossAdjustment);

    // Late joiners may have a different player-count multiplier from the one used at spawn.
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int maximum = reader.ReadInt32(), life = reader.ReadInt32();
        if (Main.netMode != NetmodeID.MultiplayerClient || maximum <= 0 || life < 0 || life > maximum)
            return;
        NPC.lifeMax = maximum;
        NPC.life = life;
    }
}

[AutoloadBossHead]
public sealed partial class ChiefEngineer : EngineerPart
{
    internal int Encounter => (int)NPC.ai[0];
    internal int Clock { get => (int)NPC.ai[1]; private set => NPC.ai[1] = value; }
    internal int Phase { get => (int)NPC.ai[2]; private set => NPC.ai[2] = value; }
    private int Absent { get => (int)NPC.ai[3]; set => NPC.ai[3] = value; }
    internal bool Running => NPC.active && NPC.life > 0 && Encounter > 0 && Absent == 0;
    internal bool Stunned => exposed > EngineerCycle.Expose - EngineerCycle.Stun;
    internal bool Frozen => flash > 8;
    private int exposed, flash;
    private Vector2 feedback, arena;
    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.Write((byte)exposed);
        writer.Write((byte)flash);
        writer.Write(feedback.X);
        writer.Write(feedback.Y);
        writer.Write(arena.X);
        writer.Write(arena.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        exposed = reader.ReadByte();
        flash = reader.ReadByte();
        feedback = new(reader.ReadSingle(), reader.ReadSingle());
        arena = new(reader.ReadSingle(), reader.ReadSingle());
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.npcFrameCount[Type] = 2;
    }

    public override void SetDefaults()
    {
        NPC.width = 146;
        NPC.height = 112;
        NPC.lifeMax = EngineerCycle.Hull;
        NPC.defense = 30;
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.lavaImmune = true;
        NPC.value = Item.buyPrice(gold: 12);
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        Music = MusicID.Boss3;
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (!Authority) return;
        Phase = 1;
        NPC.ai[0] = 1 + (Main.GameUpdateCount & 0x7FFFFF);
        NPC.netUpdate = true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.FinalDamage *= exposed > 0 ? 1.25f : Shielded(NPC) ? .34f : .55f;
    }

    internal static ChiefEngineer Resolve(int slot, int encounter) =>
        encounter > 0 && (uint)slot < Main.maxNPCs && Main.npc[slot] is { active: true, life: > 0, ModNPC: ChiefEngineer engineer }
        && engineer.Encounter == encounter ? engineer : null;

    private bool Nearby(Player player) =>
        player.active && !player.dead && !player.ghost && player.WithinRange(Phase == 3 ? arena : NPC.Center, 2600);

    private int Pick(int from)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            int slot = (from + i) % Main.maxPlayers;
            if (Nearby(Main.player[slot])) return slot;
        }
        return Main.maxPlayers;
    }

    public override void AI()
    {
        NPC.timeLeft = 750;
        if (Authority)
        {
            bool rotate = Clock > 0 && Clock % 360 == 0 && !Frozen && Absent == 0;
            if (rotate || (uint)NPC.target >= Main.maxPlayers || !Nearby(Main.player[NPC.target]))
            {
                int replacement = Pick(rotate ? NPC.target + 1 : 0);
                if (replacement != NPC.target)
                {
                    NPC.target = replacement;
                    NPC.netUpdate = true;
                }
            }
            if ((uint)NPC.target >= Main.maxPlayers) ++Absent;
            else if (Absent > 0)
            {
                Absent = Clock = 0;
                NPC.netUpdate = true;
            }
            UpdatePhase();
            if (Absent >= EngineerCycle.Retreat)
            {
                Despawn(NPC);
                return;
            }
        }
        NPC.dontTakeDamage = Absent > 0;
        if (!Running || (uint)NPC.target >= Main.maxPlayers)
        {
            NPC.velocity *= .9f;
            return;
        }

        Player focus = Main.player[NPC.target];
        if (exposed > 0) --exposed;
        if (flash > 0) --flash;
        if (Frozen)
        {
            NPC.velocity = Vector2.Zero;
            return;
        }

        Vector2 goal = focus.Center + new Vector2(210 * MathF.Sin(Clock * .011f * EngineerCycle.Pursuit), -275);
        if (Phase == 3) goal.X = Math.Clamp(goal.X, arena.X - 480, arena.X + 480);
        Vector2 delta = goal - NPC.Center;
        NPC.velocity = Vector2.Lerp(NPC.velocity, delta.SafeNormalize(Vector2.Zero) *
            (Math.Min(5, delta.Length() * .04f) * EngineerCycle.Pursuit), .09f);
        ++Clock;
        if (!Authority) return;
        Dispatch(focus);
        if (Clock % 120 == 0) NPC.netUpdate = true;
    }

    private void UpdatePhase()
    {
        int next = EngineerCycle.NextPhase(Phase, NPC.life, NPC.lifeMax);
        if (!EngineerCycle.ClearField(Phase, next, Absent)) return;
        Cleanup();
        Clock = 0;
        if (Absent == 0)
        {
            Phase = next;
            arena = (uint)NPC.target < Main.maxPlayers ? Main.player[NPC.target].Center : NPC.Center;
            if (Phase == 3) NightShiftSystem.AnnounceFence();
        }
        NPC.netUpdate = true;
    }

    private void Dispatch(Player focus)
    {
        if (EngineerCycle.Wave(Phase, Clock) is Unit wave) Deploy(wave);
        int beat = FoundrySalvo.Beat(Phase, Clock);
        if (beat != 0)
        {
            float aim = (focus.Center - NPC.Center).SafeNormalize(Vector2.UnitY).ToRotation();
            for (int pair = 0; pair < FoundrySalvo.Pairs(Phase); ++pair)
            for (int side = -1; side <= 1; side += 2)
            {
                var (round, offset) = FoundrySalvo.Lane(Phase, beat, side, pair);
                Rivet(NPC.Center, aim + offset, round);
            }
        }
        if (Phase == 1)
        {
            if (Clock % 165 == 65)
            {
                Vector2 axis = Clock / 165 % 2 == 0 ? Vector2.UnitX : Vector2.UnitY;
                Shoot<LiveRail>(focus.Center + axis * (Clock / 330 % 2 == 0 ? 150 : -150), axis, EngineerCycle.RailDamage);
            }
        }
        else
        {
            if (!Stunned && Clock % FoundrySalvo.Period == FoundrySalvo.PrismLock)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                    if (npc.ModNPC is RailArm prism && prism.BelongsTo(this))
                        prism.Volley(this, focus);
            }
            if (Clock % (Phase == 2 ? 320 : 250) == 48)
                Shoot<FurnaceCross>(NPC.Center, Vector2.Zero, EngineerCycle.CrossDamage);
            if (Phase == 3 && Clock % 30 == 1 && !HasFence())
                Shoot<MaintenanceFence>(arena, Vector2.Zero, EngineerCycle.FenceDamage);
        }
        if (!Stunned && Clock % 150 == 90 && Find(Unit.Bee, 0) != null && Find(Unit.Bee, 1) != null)
            Shoot<ArcNet>(NPC.Center, Vector2.Zero, EngineerCycle.ArcDamage);
    }

    private bool HasFence()
    {
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is MaintenanceFence fence && fence.BelongsTo(this)) return true;
        return false;
    }

    internal void Rivet(Vector2 origin, float angle, Round round) =>
        Shoot<FurnaceRivet>(origin, angle.ToRotationVector2() * (int)round, EngineerCycle.RivetDamage);

    internal void Shoot<T>(Vector2 point, Vector2 velocity, int raw) where T : FactoryHazard
    {
        if (!Authority || !Running) return;
        int occupied = 0, shots = 0;
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            ++occupied;
            if (shot.ModProjectile is FactoryHazard hazard && hazard.BelongsTo(this)) ++shots;
        }
        if (!EngineerCycle.CanFire(shots, occupied, Main.maxProjectiles)) return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), point, velocity, ModContent.ProjectileType<T>(),
            raw, 0, Main.myPlayer, NPC.whoAmI, Encounter);
    }

    internal FactoryArm Find(Unit role, int index)
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.life > 0 && npc.ModNPC is FactoryArm unit && unit.Role == role &&
                unit.Index == index && unit.BelongsTo(this)) return unit;
        return null;
    }

    private void Deploy(Unit role)
    {
        int type = role switch
        {
            Unit.Bee => ModContent.NPCType<ArcBee>(),
            Unit.Hammer => ModContent.NPCType<HammerArm>(),
            Unit.Prism => ModContent.NPCType<RailArm>(),
            _ => ModContent.NPCType<OverclockWelder>()
        };
        for (int i = 0; i < EngineerCycle.Capacity(role); ++i)
        {
            if (Find(role, i) != null) continue;
            int occupied = 0, total = 0, count = 0;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                ++occupied;
                if (npc.ModNPC is not FactoryArm arm || !arm.BelongsTo(this)) continue;
                ++total;
                if (arm.Role == role) ++count;
            }
            if (!EngineerCycle.CanDeploy(total, count, role, occupied, Main.maxNPCs)) return;
            int id = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X + (i == 0 ? -90 : 90),
                (int)NPC.Center.Y, type, ai0: NPC.whoAmI, ai1: Encounter, ai2: i, Target: NPC.target);
            if ((uint)id >= Main.maxNPCs) return;
            ((FactoryArm)Main.npc[id].ModNPC).DeploymentPhase = Phase;
            Main.npc[id].netUpdate = true;
        }
    }

    internal bool Shielded(NPC npc) => !Stunned && Find(Unit.Welder, 0) is OverclockWelder welder &&
        welder.Welding(this) == npc;

    internal void Overload(FactoryArm arm)
    {
        if (!Authority || !Running || !arm.BelongsTo(this) || arm.DeploymentPhase != Phase) return;
        ShareCredit(arm.NPC);
        feedback = arm.NPC.Center;
        flash = 14;
        if (arm.Role == Unit.Welder)
        {
            exposed = EngineerCycle.Expose;
            if (Find(Unit.Hammer, 0) is HammerArm hammer) hammer.CancelDive();
        }
        if (arm.Role is Unit.Welder or Unit.Bee)
            foreach (Projectile shot in Main.ActiveProjectiles)
                if (shot.ModProjectile is ArcNet net && net.BelongsTo(this)) shot.Kill();

        // Direct HitInfo bypasses both defense and the closed furnace damage modifier.
        int damage = EngineerCycle.Feedback(Phase, NPC.life, NPC.lifeMax, arm.Role);
        if (damage > 0)
        {
            NPC.HitInfo hit = new() { Damage = damage };
            NPC.StrikeNPC(hit, noPlayerInteraction: true);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendStrikeNPC(NPC, hit);
        }
        // Retire this formation before another kill in the same tick can hit the next phase.
        if (Running) UpdatePhase();
        NPC.netUpdate = true;
    }

    internal void ShareCredit(NPC arm)
    {
        if (!Authority) return;
        foreach (Player player in Main.ActivePlayers)
            if (arm.playerInteraction[player.whoAmI]) NPC.playerInteraction[player.whoAmI] = true;
    }

    internal static void Despawn(NPC npc)
    {
        npc.active = false;
        npc.netUpdate = true;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
    }

    private void Cleanup()
    {
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is FactoryHazard hazard && hazard.BelongsTo(this)) shot.Kill();
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is FactoryArm arm && arm.BelongsTo(this))
            {
                ShareCredit(npc);
                Despawn(npc);
            }
    }

    public override bool PreKill()
    {
        if (Authority)
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.ModNPC is FactoryArm arm && arm.BelongsTo(this)) ShareCredit(npc);
        return true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        WorkshopLoot.Personal<OverloadCore>(npcLoot);
        WorkshopLoot.Personal<DriveShaft>(npcLoot, 2);
    }

    public override void OnKill()
    {
        if (!Authority) return;
        Cleanup();
        NightShiftSystem.Win();
    }
}
