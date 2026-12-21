using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingShockwave : WyrmHazard
{
    internal const int ActiveDuration = 88;
    private const int WarningFrames = 18;
    private const float Width = 18;
    private bool fired;
    private int Delay => (int)Projectile.ai[0];
    private float Radius => 42 + Math.Max(0, Age - Delay) * 8;
    private float Exit => Projectile.ai[2] < 0 ? MathHelper.Pi : 0;
    private float Gap => Projectile.ai[2] == 0 ? 0 : WeaveRuneSigil.Gap;
    protected override bool Dangerous => Age >= Delay;
    protected override int Duration => Delay + ActiveDuration;
    protected override bool Stationary => true;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Dangerous && WyrmArt.Band(targetHitbox, Projectile.Center, Radius, Width, Exit, Gap);

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server || !Dangerous)
            return;

        if (Age == Delay && !fired)
        {
            fired = true;
            WyrmArt.Punch(Projectile.Center, Delay == 0 ? "Slam" : "Rebirth", 5);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = Delay == 0 ? -.45f : .25f }, Projectile.Center);
            Sparks(32, true);
        }
        if ((Age - Delay) % 2 == 0)
            Sparks(Main.rand.Next(2, 4), false);
    }

    private void Sparks(int count, bool burst)
    {
        Color tint = WyrmArt.Soul((int)Projectile.ai[1]);
        for (int i = 0; i < count; i++)
        {
            float angle = Exit + Gap * .5f + Main.rand.NextFloat(MathHelper.TwoPi - Gap);
            Vector2 normal = angle.ToRotationVector2();
            float speed = burst ? Main.rand.NextFloat(4, 10) : Main.rand.NextFloat(1.5f, 4);
            Vector2 at = burst ? Projectile.Center : Projectile.Center + normal * Radius;
            Dust.NewDustPerfect(at, DustID.TintableDustLighted, normal * speed, 60, tint,
                burst ? 1.4f : Main.rand.NextFloat(.75f, 1.2f)).noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int frame = Age - Delay;
        if (Main.netMode == NetmodeID.Server || frame < -WarningFrames)
            return false;

        Vector2 center = Projectile.Center;
        Color tint = WyrmArt.Soul((int)Projectile.ai[1]);
        if (frame < 0)
        {
            float charge = 1 + frame / (float)WarningFrames;
            float focus = MathHelper.SmoothStep(0, 1, charge);
            WyrmStripDrawer.DrawRing(center, Radius, 2, tint * .22f, Exit, Gap, markGap: false);
            WyrmStripDrawer.DrawRing(center, Radius + 62 * (1 - focus), 4,
                tint * (.45f + .55f * focus), Exit, Gap);
            WyrmArt.Core(center, tint * (.3f + .7f * focus), charge * 2, .45f + .85f * focus);
            return false;
        }

        if (frame < 10)
        {
            float flash = 1 - frame / 10f;
            WyrmArt.Core(center, tint * flash, 2 + frame * .08f, 2.5f * flash);
        }

        // Keep a faint cue on the damaging band through the last active tick.
        float fade = MathHelper.SmoothStep(0, 1, Math.Min((frame + 1) / 5f, (ActiveDuration - frame) / 20f));
        WyrmStripDrawer.DrawRing(center, Radius - 28, 4, tint * (.32f * fade), Exit, Gap, markGap: false);
        WyrmStripDrawer.DrawRing(center, Radius, Width, tint * (.12f + .88f * fade), Exit, Gap);
        return false;
    }
}
