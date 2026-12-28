using System;
using System.IO;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// ai[0..1] identify the encounter, ai[2] is the formation index and ai[3] is local attack time.
public abstract class FactoryArm : EngineerPart
{
    internal abstract Unit Role { get; }
    // Server-only ownership check for kills queued during a phase transition.
    internal int DeploymentPhase { get; set; }
    internal int Index => (int)NPC.ai[2];
    internal bool BelongsTo(ChiefEngineer boss) =>
        EngineerCycle.Owns(boss.NPC.whoAmI, boss.Encounter, NPC.ai[0], NPC.ai[1]);
    protected ChiefEngineer Parent => ChiefEngineer.Resolve((int)NPC.ai[0], (int)NPC.ai[1]);
    protected static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected int Age => (int)NPC.ai[3];
    protected abstract Color Signal { get; }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = Role switch { Unit.Hammer => 72, Unit.Prism => 60, _ => 42 };
        NPC.lifeMax = EngineerCycle.Life(Role);
        NPC.damage = Role == Unit.Hammer ? 52 : 0;
        NPC.defense = 18;
        NPC.knockBackResist = NPC.npcSlots = NPC.value = 0;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public sealed override void AI()
    {
        ChiefEngineer boss = Parent;
        if (boss == null)
        {
            if (Authority) ChiefEngineer.Despawn(NPC);
            return;
        }
        NPC.timeLeft = 750;
        if (!boss.Running || boss.Stunned || boss.Frozen || (uint)boss.NPC.target >= Main.maxPlayers)
        {
            NPC.velocity = Vector2.Zero;
            return;
        }
        ++NPC.ai[3];
        Act(boss, Main.player[boss.NPC.target]);
        if (Authority && Age % 90 == 0) NPC.netUpdate = true;
    }

    protected abstract void Act(ChiefEngineer boss, Player target);

    protected void Chase(Vector2 destination, float speed)
    {
        Vector2 delta = destination - NPC.Center;
        Vector2 desired = delta.SafeNormalize(Vector2.Zero) * (Math.Min(speed, delta.Length() * .19f) * EngineerCycle.Pursuit);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desired, .32f);
        NPC.rotation = NPC.velocity.X * .016f;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Parent?.Shielded(NPC) == true) modifiers.FinalDamage *= .55f;
    }

    public override void OnKill() => Parent?.Overload(this);

    protected virtual void Telegraph(ChiefEngineer boss, Vector2 screen) { }

    protected static void Rim(Vector2 center, float radius, Color tint)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out var ring))
            Main.EntitySpriteDraw(ring, center, null, tint, 0, ring.Size() / 2, radius / 102f, SpriteEffects.None);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (NPC.IsABestiaryIconDummy)
        {
            var icon = TextureAssets.Npc[Type].Value;
            float scale = Math.Min(1f, 70f / Math.Max(icon.Width, icon.Height));
            spriteBatch.Draw(icon, NPC.Center - screenPos, null, Color.White, 0, icon.Size() / 2, scale, SpriteEffects.None, 0);
            return false;
        }
        if (Parent is not ChiefEngineer boss) return false;
        Color tint = boss.Stunned ? Color.Gray : Signal;
        Vector2 center = NPC.Center - screenPos;
        if (!boss.Stunned) Telegraph(boss, screenPos);
        if (TextureAssets.Npc[Type].IsLoaded)
        {
            var texture = TextureAssets.Npc[Type].Value;
            spriteBatch.Draw(texture, center, null, Color.Lerp(tint, Color.White, .48f), NPC.rotation,
                texture.Size() / 2, 1f, 0, 0);
        }
        if (Role != Unit.Welder && ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom))
            Main.EntitySpriteDraw(bloom, center, null, new Color(tint.R, tint.G, tint.B, (byte)0) * .42f,
                0, bloom.Size() / 2, NPC.width * 1.7f / bloom.Width, SpriteEffects.None);
        return false;
    }
}

public sealed class ArcBee : FactoryArm
{
    internal override Unit Role => Unit.Bee;
    protected override Color Signal => Color.Cyan;

    protected override void Act(ChiefEngineer boss, Player target)
    {
        // Brake before the grid goes live, so the last preview matches the actual line.
        if (boss.Clock % 150 is >= 98 and < 148)
        {
            NPC.velocity *= .65f;
            return;
        }
        float angle = Age * .053f * EngineerCycle.Pursuit + Index * MathHelper.Pi;
        Chase(target.Center + new Vector2(360 * MathF.Cos(angle), 245 * MathF.Sin(angle)), 23);
    }
}

public sealed class RailArm : FactoryArm
{
    internal override Unit Role => Unit.Prism;
    protected override Color Signal => Color.Violet;
    protected override void Act(ChiefEngineer boss, Player target)
    {
        float angle = Age * .036f * EngineerCycle.Pursuit + Index * MathHelper.Pi;
        Chase(target.Center + angle.ToRotationVector2() * 510, 24);
    }

    internal void Volley(ChiefEngineer boss, Player target)
    {
        float angle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY).ToRotation();
        for (int i = -1; i <= 1; ++i) boss.Rivet(NPC.Center, angle + i * .24f, Round.Prism);
    }
}

public sealed class HammerArm : FactoryArm
{
    internal override Unit Role => Unit.Hammer;
    protected override Color Signal => Vulnerable ? Color.SpringGreen : Tick >= EngineerCycle.Lock ? Color.Red : Color.Orange;
    private int Tick => Age % 240;
    private bool Vulnerable => Tick >= EngineerCycle.Impact;
    private Vector2 impact;

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.Write(impact.X);
        writer.Write(impact.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        impact = new(reader.ReadSingle(), reader.ReadSingle());
    }

    internal void CancelDive()
    {
        if (Tick is < EngineerCycle.Lock or >= EngineerCycle.Impact) return;
        NPC.ai[3] = 0;
        impact = NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        impact != Vector2.Zero && Tick is >= EngineerCycle.Dive and < EngineerCycle.Impact &&
        Parent is { Running: true, Stunned: false, Frozen: false };

    protected override void Act(ChiefEngineer boss, Player target)
    {
        if (Tick < EngineerCycle.Lock)
        {
            Chase(target.Center + new Vector2(MathF.Sin(Age * .09f * EngineerCycle.Pursuit) * 155, -380), 26);
            return;
        }
        NPC.velocity = Vector2.Zero;
        if (Tick == EngineerCycle.Lock && Authority)
        {
            impact = target.Bottom;
            NPC.netUpdate = true;
        }
        if (impact == Vector2.Zero) return;
        if (Tick is >= EngineerCycle.Dive and < EngineerCycle.Impact)
            NPC.velocity = (impact - NPC.Center) / (EngineerCycle.Impact - Tick);
        if (Tick == EngineerCycle.Impact && Authority)
        {
            boss.Shoot<DropHammer>(impact, Vector2.Zero, EngineerCycle.HammerDamage);
            NPC.netUpdate = true;
        }
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        base.ModifyIncomingHit(ref modifiers);
        if (Vulnerable) modifiers.FinalDamage *= 1.6f;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        base.PreDraw(spriteBatch, screenPos, drawColor);
        if (NPC.IsABestiaryIconDummy) return false;
        if (Main.netMode != NetmodeID.Server && Vulnerable && Parent is { Running: true })
        {
            Vector2 center = NPC.Center - screenPos;
            float radius = 46 + (240 - Tick) * .18f;
            Rim(center, radius, Color.SpringGreen);
            Rim(center, radius + 5, Color.White);
        }
        return false;
    }

    protected override void Telegraph(ChiefEngineer boss, Vector2 screen)
    {
        if (Tick is < EngineerCycle.Lock or >= EngineerCycle.Impact || impact == Vector2.Zero) return;
        Color red = Tick % 10 < 5 ? Color.Red : Color.LightSalmon;
        Vector2 drop = impact - NPC.Center;
        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out var beam))
        {
            Rectangle band = new(20, 0, 216, 64);
            Main.EntitySpriteDraw(beam, NPC.Center - screen, band, red, drop.ToRotation(),
                new Vector2(0, 32), new Vector2(drop.Length() / band.Width, .25f), SpriteEffects.None);
        }
        else EngineerDraw.Line(NPC.Center - screen, impact - screen, 4, red);
        Rim(impact - screen, 40, red);
    }
}

public sealed class OverclockWelder : FactoryArm
{
    internal override Unit Role => Unit.Welder;
    protected override Color Signal => Color.Gold;
    private int receiver = -1;

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.hide = true;
    }

    // Keep the nozzle and the protected unit's gold rim visible in any slot order.
    public override void DrawBehind(int index)
    {
        if (Main.netMode != NetmodeID.Server) Main.instance.DrawCacheNPCProjectiles.Add(index);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.Write((short)receiver);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        receiver = reader.ReadInt16();
    }

    private NPC Target(ChiefEngineer boss)
    {
        if ((uint)receiver >= Main.maxNPCs) return null;
        NPC npc = Main.npc[receiver];
        return npc.active && npc.life > 0 && (npc == boss.NPC ||
            npc.ModNPC is FactoryArm arm && arm != this && arm.BelongsTo(boss)) ? npc : null;
    }

    internal NPC Welding(ChiefEngineer boss) =>
        Target(boss) is NPC npc && NPC.WithinRange(npc.Center, 175) ? npc : null;

    protected override void Act(ChiefEngineer boss, Player target)
    {
        if (Authority && (Age % 30 == 1 || Target(boss) == null))
        {
            NPC next = boss.NPC;
            float weakest = .65f;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.ModNPC is not FactoryArm arm || arm == this || !arm.BelongsTo(boss) || npc.life <= 0) continue;
                float fraction = (float)npc.life / npc.lifeMax;
                if (fraction >= weakest) continue;
                next = npc;
                weakest = fraction;
            }
            if (receiver != next.whoAmI)
            {
                receiver = next.whoAmI;
                NPC.netUpdate = true;
            }
        }
        if (Target(boss) is NPC ally) Chase(ally.Center + new Vector2(88, -62), 32);
        if (Authority && Age % 120 == 0 && Welding(boss) is NPC patient && patient.life < patient.lifeMax)
        {
            patient.life = Math.Min(patient.lifeMax, patient.life + patient.lifeMax / (patient == boss.NPC ? 200 : 10));
            patient.netUpdate = true;
        }
    }

    protected override void Telegraph(ChiefEngineer boss, Vector2 screen)
    {
        if (Welding(boss) is not NPC ally) return;
        Vector2 nozzle = NPC.Center - screen + new Vector2(-23, 21).RotatedBy(NPC.rotation);
        Vector2 target = ally.Center - screen;
        // Both flashes follow the same welding beat. Sparks stay at the nozzle.
        int tick = Age % 24;
        float pulse = MathHelper.SmoothStep(1, 0, tick / 10f);
        float radius = ally.width * (ally == boss.NPC ? .45f : .72f);
        Color heat = Color.Lerp(Color.Goldenrod, Color.LightYellow, pulse);
        Rim(target, radius + 3 * pulse, heat);
        if (!ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom)) return;

        void Glow(Vector2 at, float size, Color color) =>
            Main.EntitySpriteDraw(bloom, at, null, color, 0, bloom.Size() / 2, size / bloom.Width, SpriteEffects.None);
        Glow(nozzle, 26 + 24 * pulse, new Color(255, 155, 35, 0) * (.45f + .55f * pulse));
        if (pulse <= 0) return;
        Glow(target, radius * 2, new Color(255, 188, 62, 0) * (.6f * pulse));
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var flare))
            Main.EntitySpriteDraw(flare, nozzle, null, new Color(255, 220, 108, 0) * pulse,
                NPC.rotation, flare.Size() / 2, .24f, SpriteEffects.None);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 drift = new(i * 2.4f, .22f * tick - (i == 0 ? 2.7f : .8f));
            Glow(nozzle + drift * tick, 12, new Color(255, 210, 87, 0) * pulse);
        }
    }
}
