using System;
using FracturedRefrain.Common.Hardmode.Engineer;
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

    protected override void Act(Entity focus, ChiefEngineer boss)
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
        NPC.velocity.X = Timer < 108 ? 0 : NPC.ai[1] * 13;
        if (Timer >= 146 || (Timer > 108 && NPC.collideX))
        {
            Timer = 0;
            NPC.velocity.X = 0;
            if (Authority) NPC.netUpdate = true;
        }
    }

    protected override void Warning(Vector2 screen)
    {
        if (Timer is >= 60 and < 108)
            ShiftSigns.Dots(NPC.Center - screen, NPC.Center - screen + Vector2.UnitX * NPC.ai[1] * 494, Color.OrangeRed);
    }
}

public sealed class LadderCart : ShiftMachine
{
    public override void SetDefaults() => Machine(340, 30, false);
    protected override void Act(Entity focus, ChiefEngineer boss)
    {
        if (Authority && Timer <= 0)
        {
            NPC.ai[1] = focus.Center.X >= NPC.Center.X ? 1 : -1;
            Timer = 120;
            NPC.netUpdate = true;
        }
        --Timer;
        NPC.direction = NPC.ai[1] < 0 ? -1 : 1;
        NPC.velocity.X = NPC.direction * 2.5f;
        if (NPC.collideX && NPC.collideY) NPC.velocity.Y = -7;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (modifiers.HitDirection == -NPC.direction) modifiers.FinalDamage *= .2f;
    }

    protected override void Warning(Vector2 screen)
    {
        Vector2 front = NPC.Center - screen + NPC.direction * Vector2.UnitX * 21;
        ShiftSigns.Dots(front - Vector2.UnitY * 20, front + Vector2.UnitY * 20, Color.Cyan);
    }
}

public sealed class RivetGunner : ShiftMachine
{
    private Vector2 Aim => new(NPC.ai[1], NPC.ai[2]);
    protected override bool FacingLeft => Timer >= 75 && Aim != Vector2.Zero ? Aim.X < NPC.Center.X : base.FacingLeft;
    public override void SetDefaults() => Machine(200, 20, true);

    protected override void Act(Entity focus, ChiefEngineer boss)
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
        if (Timer is 135 or 147 or 159 && Authority)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, NPC.DirectionTo(Aim) * 12,
                ModContent.ProjectileType<HotRivet>(), 18, 0, Main.myPlayer);
        if (Timer >= 165) Timer = 0;
    }

    protected override void Warning(Vector2 screen)
    {
        if (Timer < 75 || Aim == Vector2.Zero) return;
        ShiftSigns.Dots(NPC.Center - screen, Aim - screen, Color.Orange);
        ShiftSigns.Ring(Aim - screen, 18, Color.Orange);
    }
}

public sealed class ChalkSurveyor : ShiftMachine
{
    protected override bool FacingLeft => NPC.velocity.X < 0;
    public override void SetDefaults() => Machine(205, 23, true);

    protected override void Act(Entity focus, ChiefEngineer boss)
    {
        Fly(focus.Center + new Vector2(275 * MathF.Cos(Timer * MathHelper.TwoPi / 180), -190));
        if (++Timer == 75 && Authority)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), focus.Center, Vector2.Zero,
                ModContent.ProjectileType<SteamVent>(), 21, 0, Main.myPlayer);
        if (Timer >= 180) Timer = 0;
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
    private const int Radius = 74, Delay = 84;
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.width = Projectile.height = Radius * 2;
    }

    public override bool? CanDamage() => Projectile.ai[0] < Delay ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Projectile.WithinRange(closest, Radius);
    }

    public override void AI()
    {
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
        bool warning = Projectile.ai[0] < Delay;
        var steam = TextureAssets.Projectile[Type].Value;
        Main.spriteBatch.Draw(steam, center, null, Color.White * (warning ? .35f : 1f),
            0, steam.Size() / 2, 1f, SpriteEffects.None, 0);
        var ring = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Puff/LandingRing",
            AssetRequestMode.ImmediateLoad).Value;
        ShiftSigns.Ring(center, Radius, warning ? Color.OrangeRed : Color.White, ring);
        if (warning)
            ShiftSigns.Ring(center, Radius * (1 - Projectile.ai[0] / Delay), Color.WhiteSmoke, ring);
        return false;
    }
}

internal static class ShiftSigns
{
    internal static void Ring(Vector2 center, float radius, Color color, Texture2D ring = null)
    {
        ring ??= TextureAssets.Extra[ExtrasID.KeybrandRing].Value;
        Main.spriteBatch.Draw(ring, center, null, color, 0, ring.Size() / 2,
            radius * 2 / ring.Width, SpriteEffects.None, 0);
    }

    internal static void Dots(Vector2 from, Vector2 to, Color color)
    {
        var glow = TextureAssets.Extra[ExtrasID.ThePerfectGlow].Value;
        int steps = Math.Clamp((int)(Vector2.Distance(from, to) / 12), 1, 96);
        for (int i = 0; i <= steps; i++)
            Main.spriteBatch.Draw(glow, Vector2.Lerp(from, to, (float)i / steps), null, color, 0,
                glow.Size() / 2, 16f / glow.Width, SpriteEffects.None, 0);
    }
}
