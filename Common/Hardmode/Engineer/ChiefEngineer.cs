using System;
using System.IO;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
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
public sealed class ChiefEngineer : EngineerPart
{
    internal const int Rail = 1, Hammer = 2;
    private const int Round = 360, Overload = 480, Retreat = 900;
    internal int Encounter => (int)NPC.ai[0];
    private int Clock { get => (int)NPC.ai[1]; set => NPC.ai[1] = value; }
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
        NPC.width = 146;
        NPC.height = 112;
        NPC.lifeMax = 14500;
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
        if (Clock >= 0) modifiers.FinalDamage *= .3f;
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

        Player focus = Main.player[NPC.target];
        if (Clock < 0)
        {
            NPC.velocity = Vector2.Zero;
            if (++Clock == 0 && Authority)
            {
                Broken = 0;
                InstallArms();
                NPC.netUpdate = true;
            }
            return;
        }

        Vector2 goal = focus.Center + new Vector2(285 * MathF.Sin(Clock * .011f), -285);
        Vector2 desired = (goal - NPC.Center) * .075f;
        if (desired.LengthSquared() > 196) desired = Vector2.Normalize(desired) * 14;
        NPC.velocity = Vector2.Lerp(NPC.velocity, desired, .12f);
        ++Clock;
        if (!Authority) return;
        int limit = Round * (4 - (Broken & 1) - ((Broken >> 1) & 1));
        if (Clock >= limit)
        {
            Clock = -Overload;
            NPC.velocity = Vector2.Zero;
            NPC.netUpdate = true;
            StopAttacks();
            return;
        }

        int tick = Clock % Round;
        if (tick == 1)
        {
            InstallArms();
            if (FindArm(Rail) != null)
            {
                float offset = Clock / Round % 2 == 0 ? 160 : -160;
                Shoot<LiveRail>(focus.Center + new Vector2(offset, 0), 24);
            }
            NPC.netUpdate = true;
        }
        if (tick == 121 && FindArm(Hammer) != null)
        {
            int selected = Pick(nextHammer);
            if (selected < Main.maxPlayers)
            {
                nextHammer = (selected + 1) % Main.maxPlayers;
                Shoot<DropHammer>(Main.player[selected].Bottom, 30);
            }
        }
        if (Clock == 240 && !HasDrone() && Broken != (Rail | Hammer))
        {
            int drone = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Bottom.Y,
                ModContent.NPCType<WelderDrone>(), ai3: NPC.whoAmI + 1);
            if (drone < Main.maxNPCs) Main.npc[drone].netUpdate = true;
        }
    }

    private void Shoot<T>(Vector2 point, int raw) where T : FactoryHazard =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), point, Vector2.Zero, ModContent.ProjectileType<T>(),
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
            if (index < Main.maxNPCs) Main.npc[index].netUpdate = true;
        }
    }

    internal Vector2 Socket(int side) => NPC.Center + new Vector2(side == Rail ? -158 : 158, 45);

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

    public override bool PreDraw(Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = texture.Frame(1, Main.npcFrameCount[Type], 0, Clock < 0 ? 1 : 0);
        spriteBatch.Draw(texture, NPC.Center - screenPos, frame, Color.White, 0, frame.Size() / 2, 1f, 0, 0);
        return false;
    }
}
