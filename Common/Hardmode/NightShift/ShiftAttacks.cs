using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.NightShift;

public sealed class LineRoller : ShiftMachine
{
    protected override bool FacingLeft => Timer >= 60 ? NPC.ai[1] < 0 : NPC.velocity.X < 0;
    public override void SetDefaults() => Machine(240, 36, false);

    protected override void Act(Entity focus)
    {
        NPC.rotation += NPC.velocity.X / 16;
        ++Timer;
        if (Timer < 60)
        {
            Walk(focus, 3);
            return;
        }
        if (Timer == 60 && Authority)
        {
            NPC.ai[1] = focus.Center.X > NPC.Center.X ? 1 : -1;
            NPC.netUpdate = true;
        }
        NPC.velocity.X = Timer < 108 ? 0 : NPC.ai[1] * 16;
        if (Timer >= 139 || (Timer > 108 && NPC.collideX))
        {
            Timer = 0;
            NPC.velocity.X = 0;
            if (Authority) NPC.netUpdate = true;
        }
    }

    protected override void Warning(Vector2 screen)
    {
        if (Timer is < 60 or >= 108) return;
        Vector2 at = NPC.Center - screen;
        Vector2 end = at + Vector2.UnitX * NPC.ai[1] * 496;
        ShiftSigns.Line(at, end, Timer < 92 ? Color.Gold : Color.OrangeRed);
        ShiftSigns.Ring(at, 18 + (108 - Timer) * .6f, Color.OrangeRed);
    }
}

public sealed class LadderCart : ShiftMachine
{
    public override void SetDefaults() => Machine(340, 30, false);
    protected override void Act(Entity focus)
    {
        if (Authority && Timer <= 0)
        {
            NPC.ai[1] = focus.Center.X >= NPC.Center.X ? 1 : -1;
            Timer = 120;
            NPC.netUpdate = true;
        }
        if (NPC.ai[2] > 1) --NPC.ai[2];
        --Timer;
        NPC.direction = NPC.ai[1] < 0 ? -1 : 1;
        NPC.velocity.X = NPC.direction * 2.5f;
        if (NPC.collideX && NPC.collideY) NPC.velocity.Y = -7;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (modifiers.HitDirection == 0) return;
        if (NPC.ai[2] == 0 && modifiers.HitDirection == -NPC.direction) modifiers.FinalDamage *= .45f;
        else if (NPC.ai[2] != 0 || modifiers.HitDirection == NPC.direction) modifiers.FinalDamage *= 1.5f;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (!Authority || !ShiftRules.BatteryHit((int)NPC.ai[1], hit.HitDirection, NPC.ai[2] != 0)) return;
        NPC.ai[2] = 21;
        NPC.netUpdate = true;
        Overload(NPC.Center, 300, 150, true);
    }

    protected override void Warning(Vector2 screen)
    {
        if (NPC.ai[2] > 1)
            ShiftSigns.Ring(NPC.Center - screen, (22 - NPC.ai[2]) * 15, Color.Cyan);
        if (NPC.ai[2] != 0) return;
        Vector2 front = NPC.Center - screen + NPC.direction * Vector2.UnitX * 21;
        ShiftSigns.Dots(front - Vector2.UnitY * 20, front + Vector2.UnitY * 20, Color.Cyan);
    }

    internal void DrawBattery(Vector2 screen)
    {
        // The cell is centered at (7, 18) on the right-facing, bottom-aligned 38x34 cart.
        if (NPC.ai[2] == 0)
            ShiftSigns.Ring(NPC.Bottom - screen + new Vector2(FacingLeft ? 12 : -12, -16), 11, Color.Yellow);
    }
}

public class RivetGunner : ShiftMachine
{
    private Vector2 Aim => new(NPC.ai[1], NPC.ai[2]);
    protected override bool FacingLeft => Timer >= 75 && Aim != Vector2.Zero ? Aim.X < NPC.Center.X : base.FacingLeft;
    public override void SetDefaults() => Machine(200, 20, true);

    protected override void Act(Entity focus)
    {
        ++Timer;
        if (Timer < 75)
        {
            int side = NPC.Center.X > focus.Center.X ? 1 : -1;
            Fly(focus.Center + new Vector2(side * 245, -260));
            NPC.direction = -side;
            return;
        }
        NPC.velocity = Vector2.Zero;
        if (Timer == 75 && Authority)
        {
            NPC.ai[1] = focus.Center.X;
            NPC.ai[2] = focus.Center.Y;
            NPC.netUpdate = true;
        }
        if (Timer is 129 or 138 or 147 && Authority)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                (Mark((int)(Timer - 138) / 9) - NPC.Center).SafeNormalize(Vector2.UnitY) * 15,
                ModContent.ProjectileType<HotRivet>(), ShiftRules.RivetDamage, 0, Main.myPlayer);
        if (Timer >= 158)
        {
            Timer = NPC.ai[1] = NPC.ai[2] = 0;
            if (Authority) NPC.netUpdate = true;
        }
    }

    protected override void Warning(Vector2 screen)
    {
        if (Timer < 75 || Aim == Vector2.Zero) return;
        for (int i = -1; i <= 1; i++)
        {
            Vector2 at = Mark(i) - screen;
            ShiftSigns.Line(NPC.Center - screen, at, Timer < 110 ? Color.Gold : Color.OrangeRed);
            ShiftSigns.Ring(at, 12, Color.Orange);
        }
    }

    private Vector2 Mark(int i) => Aim + Vector2.UnitX * i * (this is YellowForeman ? 108 : 52);
}

public sealed class YellowForeman : RivetGunner
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/NightShift/RivetGunner";
    public override void SetDefaults()
    {
        Machine(340, 24, true);
        NPC.knockBackResist = 0;
    }
}

public sealed class ChalkSurveyor : ShiftMachine
{
    protected override bool FacingLeft => NPC.velocity.X < 0;
    public override void SetDefaults() => Machine(205, 23, true);

    protected override void Act(Entity focus)
    {
        Fly(focus.Center + new Vector2(275 * MathF.Cos(Timer * MathHelper.TwoPi / 180), -190));
        if (++Timer == 60 && Authority)
        {
            foreach (Player player in Main.ActivePlayers)
            {
                if (!NightShiftSystem.Nearby(player)) continue;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), player.Center, Vector2.Zero,
                    ModContent.ProjectileType<SteamVent>(), ShiftRules.SteamDamage, 0, Main.myPlayer,
                    0, NPC.whoAmI, CrewId);
            }
        }
        if (Timer >= 210) Timer = 0;
    }

    public override bool PreKill()
    {
        if (Authority)
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.ModProjectile is SteamVent && p.ai[1] == NPC.whoAmI && p.ai[2] == CrewId)
                    p.Kill();
        return base.PreKill();
    }
}

public abstract class ShiftHazard : ModProjectile
{
    public override string LocalizationCategory => "NightShift.Projectiles";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.hostile = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 105;
        Projectile.netImportant = true;
    }
}

public sealed class HotRivet : ShiftHazard
{
    public override void AI() => Projectile.rotation += .32f;
    public override Color? GetAlpha(Color lightColor) => Color.White;
}

public sealed class SteamVent : ShiftHazard
{
    private const int Radius = 74, Delay = ShiftRules.GridTicks;
    private static Asset<Texture2D> warningRing;
    public override void Load()
    {
        if (Main.netMode != NetmodeID.Server && !Main.dedServ)
            warningRing = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Puff/LandingRing");
    }
    public override void Unload() => warningRing = null;
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.width = Projectile.height = Radius * 2;
    }

    public override bool? CanDamage() => Projectile.ai[1] >= 0 ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Projectile.WithinRange(closest, Radius);
    }

    public override void AI()
    {
        if (Projectile.ai[1] >= 0)
        {
            Projectile.ai[0] = Math.Min(Delay, Projectile.ai[0] + 1);
            if (Main.netMode == NetmodeID.MultiplayerClient) return;
            int slot = (int)Projectile.ai[1];
            if ((uint)slot >= Main.maxNPCs || Main.npc[slot] is not { active: true, life: > 0, ModNPC: ChalkSurveyor bee }
                || bee.CrewId != Projectile.ai[2] || !NightShiftSystem.InBounds(bee.NPC))
            {
                Projectile.Kill();
                return;
            }
            if (Projectile.ai[0] < Delay) return;
            Projectile.ai[1] = -1; // Only the server commits a surviving forecast.
            Projectile.netUpdate = true;
        }
        if (++Projectile.ai[0] >= Delay + 21)
        {
            Projectile.Kill();
            return;
        }
        if (Main.netMode == NetmodeID.Server || Projectile.ai[0] < Delay) return;
        for (int i = 0; i < 6; i++)
            Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(Radius, Radius),
                DustID.Smoke, -Vector2.UnitY * 2, 40, Color.White, 2).noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 center = Projectile.Center - Main.screenPosition;
        bool warning = Projectile.ai[1] >= 0;
        if (warning)
        {
            for (int i = -60; i <= 60; i += 20)
            {
                float half = MathF.Sqrt(Radius * Radius - i * i);
                Color color = Projectile.ai[0] < Delay - 20 ? Color.Gold : Color.OrangeRed;
                ShiftSigns.Line(center + new Vector2(i, -half), center + new Vector2(i, half), color);
                ShiftSigns.Line(center + new Vector2(-half, i), center + new Vector2(half, i), color);
            }
        }
        if (!TextureAssets.Projectile[Type].IsLoaded) return false;
        var steam = TextureAssets.Projectile[Type].Value;
        Main.spriteBatch.Draw(steam, center, null, Color.White * (warning ? .35f : 1f),
            0, steam.Size() / 2, 1f, SpriteEffects.None, 0);
        var ring = warningRing?.IsLoaded == true ? warningRing.Value : null;
        ShiftSigns.Ring(center, Radius, warning ? Color.OrangeRed : Color.White, ring);
        if (warning)
            ShiftSigns.Ring(center, Radius * (1 - Projectile.ai[0] / Delay), Color.WhiteSmoke, ring);
        return false;
    }
}

internal static class ShiftSigns
{
    internal static void Line(Vector2 from, Vector2 to, Color color, float width = 2)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Vector2 delta = to - from;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), color,
            delta.ToRotation(), Vector2.Zero, new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }

    internal static void Ring(Vector2 center, float radius, Color color, Texture2D ring = null)
    {
        if (Main.netMode == NetmodeID.Server) return;
        if (ring == null && !TextureAssets.Extra[ExtrasID.KeybrandRing].IsLoaded)
        {
            for (int i = 0; i < 20; i++)
                Line(center + (i * MathHelper.TwoPi / 20).ToRotationVector2() * radius,
                    center + ((i + 1) * MathHelper.TwoPi / 20).ToRotationVector2() * radius, color);
            return;
        }
        ring ??= TextureAssets.Extra[ExtrasID.KeybrandRing].Value;
        Main.spriteBatch.Draw(ring, center, null, color, 0, ring.Size() / 2,
            radius * 2 / ring.Width, SpriteEffects.None, 0);
    }

    internal static void Dots(Vector2 from, Vector2 to, Color color)
    {
        if (!TextureAssets.Extra[ExtrasID.ThePerfectGlow].IsLoaded) return;
        var glow = TextureAssets.Extra[ExtrasID.ThePerfectGlow].Value;
        int steps = Math.Clamp((int)(Vector2.Distance(from, to) / 12), 1, 96);
        for (int i = 0; i <= steps; i++)
            Main.spriteBatch.Draw(glow, Vector2.Lerp(from, to, (float)i / steps), null, color, 0,
                glow.Size() / 2, 16f / glow.Width, SpriteEffects.None, 0);
    }
}
