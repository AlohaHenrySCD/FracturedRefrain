using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

internal enum RuneMode { Shield, Seal, Gate }

public sealed class WeaveRuneSigil : WyrmHazard
{
    private const int Warning = 30, PushDuration = 68;
    private const float ShieldRadius = 580, ShieldWidth = 30;
    private static readonly float HalfArc = MathF.Asin(290 / ShieldRadius);
    internal const float SealRadius = 235;
    internal const float Gap = 1.04f;
    private const float Width = 20;

    private RuneMode Mode => (RuneMode)(int)Projectile.ai[0];
    private int Delay => (int)Projectile.ai[1] + (Mode == RuneMode.Shield ? Warning : 0);
    protected override int Duration => Delay + (Mode == RuneMode.Shield ? PushDuration : Mode == RuneMode.Gate ? 4 : 13);
    protected override bool Stationary => true;
    protected override bool Dangerous => Mode != RuneMode.Gate && Age >= Delay;
    private float Radius => Mode == RuneMode.Gate ? 54 : SealRadius + Math.Max(0, Delay - 30 - Age) * 3;
    private float Exit => Projectile.ai[2] < 0 ? MathHelper.Pi : 0;

    // Center stays at the server's spawn point, even in snapshots sent during the push.
    // Sum 68 steps from 10 to 24 px, so the final damaging frame is 1,156 px ahead.
    private float Heading => Projectile.ai[2];
    private Vector2 ArcCenter
    {
        get
        {
            int n = Math.Max(0, Age - Delay + 1);
            float travel = n * (10 + 7f * (n - 1) / (PushDuration - 1));
            return Projectile.Center + Heading.ToRotationVector2() * (travel - ShieldRadius);
        }
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Dangerous)
            return false;
        if (Mode != RuneMode.Shield)
            return WyrmArt.Band(targetHitbox, Projectile.Center, Radius, Width, Exit, Gap);

        // Twenty-four chords follow the wider 580 px ridge to within 0.14 px, including the tips.
        Vector2 center = ArcCenter;
        Vector2 last = center + (Heading - HalfArc).ToRotationVector2() * ShieldRadius;
        for (int i = 1; i <= 24; i++)
        {
            Vector2 next = center + (Heading - HalfArc + i * HalfArc / 12).ToRotationVector2() * ShieldRadius;
            if (WyrmArt.IntersectsLine(targetHitbox, last, next, ShieldWidth))
                return true;
            last = next;
        }
        return false;
    }

    private bool opened;

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (Mode == RuneMode.Shield)
        {
            if (!Dangerous)
                return;
            if (Age == Delay)
                SoundEngine.PlaySound(SoundID.Item33 with { Pitch = .3f, Volume = .45f }, Projectile.Center);
            Vector2 center = ArcCenter;
            for (int i = 0; i < (Age == Delay ? 18 : 3); i++)
            {
                Vector2 normal = (Heading + Main.rand.NextFloat(-HalfArc, HalfArc)).ToRotationVector2();
                Dust.NewDustPerfect(center + normal * ShieldRadius, DustID.TintableDustLighted,
                    normal * Main.rand.NextFloat(2, 7), 75, WyrmArt.Soul(2), Main.rand.NextFloat(.75f, 1.25f)).noGravity = true;
            }
            return;
        }
        if (Age == 0 && Mode == RuneMode.Gate && !opened)
        {
            opened = true;
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -.42f, Volume = .7f }, Projectile.Center);
        }
        if (Age == Delay)
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(2), 24);
    }

    private void DrawShield(Color tint)
    {
        int frame = Age - Delay;
        if (frame < -Warning)
            return;
        float charge = MathHelper.SmoothStep(0, 1, (frame + Warning) / 18f);
        float fade = MathHelper.SmoothStep(0, 1, (PushDuration - frame) / 12f);
        float arc = HalfArc * (.25f + .75f * charge);
        float strength = Dangerous ? .32f + .68f * fade : .4f + .4f * charge;
        Vector2 center = ArcCenter;
        float gap = MathHelper.TwoPi - 2 * arc;
        if (Dangerous)
            WyrmStripDrawer.DrawRing(center, ShieldRadius - 8, 76, new Color(122, 38, 255) * (.52f * fade),
                Heading + MathHelper.Pi, gap, markGap: false);
        WyrmStripDrawer.DrawRing(center, ShieldRadius, Dangerous ? ShieldWidth : 5 + 10 * charge,
            tint * strength, Heading + MathHelper.Pi, gap, markGap: false);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 end = center + (Heading + sign * arc).ToRotationVector2() * ShieldRadius;
            WyrmArt.Core(end, tint * strength, sign * Age * .09f, .95f * strength);
        }
        if (Dangerous)
            return;

        Vector2 forward = Heading.ToRotationVector2();
        Vector2 side = new(-forward.Y, forward.X);
        for (int i = 0; i < 3; i++)
        {
            Vector2 tip = Projectile.Center - forward * (30 + 30 * i - 10 * (frame + Warning) / Warning);
            for (int sign = -1; sign <= 1; sign += 2)
                WyrmStripDrawer.DrawBeam(tip - forward * 18 + side * (sign * 24), tip,
                    tint * (1 - .16f * i), 9, 1, false);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color tint = WyrmArt.Soul(2);
        if (Mode == RuneMode.Shield)
        {
            DrawShield(tint);
            return false;
        }
        if (Mode == RuneMode.Gate)
        {
            var tex = TextureAssets.Projectile[Type].Value;
            Main.spriteBatch.Draw(tex, Projectile.Center - Main.screenPosition, null,
                tint * .85f, Age * .055f, tex.Size() / 2, Radius * 2 / tex.Width, 0, 0);
        }
        WyrmStripDrawer.DrawRing(Projectile.Center, Radius, Dangerous ? Width : 3, tint, Exit,
            Mode == RuneMode.Seal ? Gap : 0);
        return false;
    }
}
