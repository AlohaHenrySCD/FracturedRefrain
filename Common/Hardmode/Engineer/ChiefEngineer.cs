using System;
using System.IO;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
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
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * .72f * balance * bossAdjustment);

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
    internal const int Rail = 1, Hammer = 2;
    private const int Retreat = 900;
    internal int Encounter => (int)NPC.ai[0];
    private EngineerCycle Cycle => EngineerCycle.Decode((int)NPC.ai[1]);
    private int Clock => Cycle.Tick;
    internal int Phase => Cycle.Phase;
    private Vector2 CoreCenter => NPC.Center + new Vector2(0, 18);
    internal Vector2 Shoulder(int sign) => NPC.Center + new Vector2(sign * 116, -10);
    private static Vector2 StackOffset(int sign, bool secondary) =>
        secondary ? new Vector2(sign * 104, -88) : new Vector2(sign * 72, -110);
    private int Broken { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    private int Absent { get => (int)NPC.ai[3]; set => NPC.ai[3] = value; }
    internal bool Running => NPC.active && NPC.life > 0 && Clock >= 0 && Absent == 0;
    internal bool Working(int side) => Running && (Broken & side) == 0;
    private int nextHammer;
    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.npcFrameCount[Type] = 2;
    }

    public override void SetDefaults()
    {
        NPC.width = 232;
        NPC.height = 178;
        NPC.lifeMax = 24000;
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
        NPC.ai[0] = 1 + (Main.GameUpdateCount & 0x7FFFFF);
        NPC.netUpdate = true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Clock >= 0) modifiers.FinalDamage *= .35f;
    }

    internal static ChiefEngineer Resolve(int slot, int encounter) =>
        (uint)slot < Main.maxNPCs && Main.npc[slot] is { active: true, ModNPC: ChiefEngineer engineer }
        && engineer.Encounter == encounter ? engineer : null;

    private bool Nearby(Player player) =>
        player.active && !player.dead && !player.ghost && player.WithinRange(NPC.Center, 2600);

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
            if (NPC.target >= Main.maxPlayers || !Nearby(Main.player[NPC.target]))
            {
                int replacement = Pick(0);
                if (replacement != NPC.target)
                {
                    if (replacement < Main.maxPlayers) StopAttacks();
                    NPC.target = replacement;
                    NPC.netUpdate = true;
                }
            }
            if (NPC.target >= Main.maxPlayers)
            {
                if (++Absent == 1)
                {
                    StopAttacks();
                    NPC.netUpdate = true;
                }
                if (Absent >= Retreat)
                {
                    Cleanup();
                    Despawn(NPC);
                    return;
                }
            }
            else if (Absent > 0)
            {
                Absent = 0;
                NPC.netUpdate = true;
            }
        }
        NPC.dontTakeDamage = Absent > 0;
        if (Absent > 0 || NPC.target >= Main.maxPlayers)
        {
            NPC.velocity *= .9f;
            return;
        }

        EngineerCycle previous = Cycle;
        // Clients advance motion but only the server can change gear.
        EngineerCycle cycle = previous.Next(Authority ? NPC.life : NPC.lifeMax, NPC.lifeMax, Broken);
        NPC.ai[1] = cycle.Packed;
        if (Main.netMode != NetmodeID.Server) UpdateEffects(cycle);
        if (Authority && (cycle.Phase != previous.Phase || cycle.Tick == -cycle.Overload))
        {
            StopAttacks();
            NPC.netUpdate = true;
        }
        if (cycle.Tick <= 0)
        {
            NPC.velocity = Vector2.Zero;
            if (cycle.Tick == 0 && Authority)
            {
                Broken = 0;
                InstallArms();
                NPC.netUpdate = true;
            }
            return;
        }

        Player focus = Main.player[NPC.target];
        float sweep = MathF.Sin(MathHelper.Pi * cycle.Tick / cycle.Length) * (cycle.Round % 2 == 0 ? 1 : -1);
        Vector2 goal = focus.Center + new Vector2(285 * sweep, -285 + (cycle.Phase - 1) * 32);
        Vector2 desired = (goal - NPC.Center) * .09f;
        float speed = 13 + 3 * cycle.Phase;
        if (desired.LengthSquared() > speed * speed) desired = Vector2.Normalize(desired) * speed;
        NPC.velocity = Vector2.Lerp(NPC.velocity, desired, .15f);
        if (!Authority) return;
        if (cycle.Tick == 1)
        {
            InstallArms();
            NPC.netUpdate = true;
        }

        if (cycle.Cross)
            Shoot<FurnaceCross>(focus.Center, 32, cycle.Round < 2 ? Vector2.UnitX : -Vector2.UnitX);
        if (cycle.Rail && Working(Rail) && FindArm(Rail) != null)
        {
            float offset = cycle.Round % 2 == 0 ? 160 : -160;
            Vector2 axis = cycle.Vertical ? Vector2.UnitY : Vector2.UnitX;
            Shoot<LiveRail>(focus.Center + axis * offset, 27, axis);
        }
        if (cycle.Hammer && Working(Hammer) && FindArm(Hammer) != null)
        {
            int selected = Pick(nextHammer);
            if (selected < Main.maxPlayers)
            {
                nextHammer = (selected + 1) % Main.maxPlayers;
                Shoot<DropHammer>(Main.player[selected].Bottom, 34);
            }
        }
        if (cycle.Volley)
        {
            Vector2 muzzle = CoreCenter;
            Vector2 lead = focus.velocity * 48;
            if (lead.LengthSquared() > 740 * 740) lead = Vector2.Normalize(lead) * 740;
            Vector2 aim = (focus.Center + lead - muzzle).SafeNormalize(Vector2.UnitY);
            Shoot<RivetFan>(muzzle, 24, aim);
        }
        if (cycle.Drone && !HasDrone() && Broken != (Rail | Hammer))
        {
            int drone = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Bottom.Y,
                ModContent.NPCType<WelderDrone>(), ai3: NPC.whoAmI + 1);
            if (drone < Main.maxNPCs) Main.npc[drone].netUpdate = true;
        }
    }

    private void VentSteam(int phase)
    {
        SoundEngine.PlaySound(SoundID.Item37 with { Pitch = phase == 3 ? -.5f : -.2f }, NPC.Center);
        for (int i = 0; i < 24; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            Vector2 vent = NPC.Center + StackOffset(side, phase == 3 && i % 4 >= 2);
            Vector2 velocity = new(side * Main.rand.NextFloat(0, 6), Main.rand.NextFloat(-12, -3));
            Dust.NewDustPerfect(vent, i % 3 == 0 ? DustID.Torch : DustID.Smoke,
                velocity, 70, default, 1.8f).noGravity = true;
        }
    }

    private void Shoot<T>(Vector2 point, int raw, Vector2 direction = default) where T : FactoryHazard =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), point, direction, ModContent.ProjectileType<T>(),
            raw, 0, Main.myPlayer, NPC.whoAmI, Encounter);

    internal void ShareCredit(NPC arm)
    {
        if (!Authority) return;
        foreach (Player player in Main.ActivePlayers)
            if (arm.playerInteraction[player.whoAmI]) NPC.playerInteraction[player.whoAmI] = true;
    }

    private NPC FindArm(int side)
    {
        foreach (NPC arm in Main.ActiveNPCs)
            if (arm.ModNPC is FactoryArm part && part.Side == side && part.BelongsTo(this)) return arm;
        return null;
    }

    private void InstallArms()
    {
        Install(Rail, ModContent.NPCType<RailArm>());
        Install(Hammer, ModContent.NPCType<HammerArm>());
        void Install(int side, int type)
        {
            if (!Working(side) || FindArm(side) != null) return;
            Vector2 position = Socket(side);
            int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)position.X, (int)position.Y, type,
                ai0: NPC.whoAmI, ai1: Encounter);
            if (index < Main.maxNPCs)
            {
                // NewNPC accepts a bottom coordinate. Align the first snapshot
                // to the same center that FactoryArm.AI will follow.
                Main.npc[index].Center = position;
                Main.npc[index].netUpdate = true;
            }
        }
    }

    internal Vector2 Socket(int side)
    {
        EngineerCycle cycle = Cycle;
        int sign = side == Rail ? -1 : 1;
        if (cycle.Tick <= 0) return NPC.Center + new Vector2(sign * 216, 90);
        (int age, int lift) = ArmTiming(cycle, side);
        float extension = Math.Clamp(Math.Min(age / (lift - 1f), (lift + 12 - age) / 12f), 0, 1);
        return NPC.Center + new Vector2(sign * (242 + 34 * extension), 68 - 68 * extension);
    }

    private static (int Age, int Lift) ArmTiming(EngineerCycle cycle, int side) => side == Rail
        ? (cycle.CrossRound ? -1 : cycle.Tick - 1, 72)
        : (cycle.Tick - cycle.HammerStart, 54);

    internal void LoseArm(FactoryArm arm)
    {
        if (!Authority || !arm.BelongsTo(this)) return;
        ShareCredit(arm.NPC);
        Broken |= arm.Side;
        StopAttacks(arm.Side);
        NPC.netUpdate = true;
    }

    public NPC RepairTarget()
    {
        if (!Running) return null;
        NPC damaged = null;
        foreach (NPC arm in Main.ActiveNPCs)
        {
            if (arm.ModNPC is not FactoryArm part || !part.BelongsTo(this) || !Working(part.Side) ||
                arm.life <= 0 || arm.life >= arm.lifeMax) continue;
            if (damaged == null || arm.life < damaged.life) damaged = arm;
        }
        return damaged;
    }

    private bool IsDrone(NPC npc) => npc.ModNPC is WelderDrone && npc.ai[3] == NPC.whoAmI + 1;
    private bool HasDrone()
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (IsDrone(npc)) return true;
        return false;
    }

    private void StopAttacks(int side = 0)
    {
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is FactoryHazard hazard && shot.ai[0] == NPC.whoAmI &&
                shot.ai[1] == Encounter && (side == 0 || hazard.Side == side)) shot.Kill();
    }

    internal static void Despawn(NPC npc)
    {
        npc.active = false;
        npc.netUpdate = true;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
    }

    private void Cleanup()
    {
        StopAttacks();
        foreach (NPC npc in Main.ActiveNPCs)
            if (IsDrone(npc) || npc.ModNPC is FactoryArm arm && arm.BelongsTo(this)) Despawn(npc);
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
