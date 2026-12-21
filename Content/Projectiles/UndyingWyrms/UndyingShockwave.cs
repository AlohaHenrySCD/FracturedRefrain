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
    private const float Width = 18;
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
        if (Main.netMode == NetmodeID.Server || Age != Delay || fired)
            return;
        fired = true;
        WyrmArt.Punch(Projectile.Center, Delay == 0 ? "Slam" : "Rebirth", 5);
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = Delay == 0 ? -.45f : .25f }, Projectile.Center);
        WyrmArt.Burst(Projectile.Center, WyrmArt.Soul((int)Projectile.ai[1]), 32);
    }

    private bool fired;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Age >= Delay - 18)
        {
            Color tint = WyrmArt.Soul((int)Projectile.ai[1]);
            WyrmStripDrawer.DrawRing(Projectile.Center, Radius, Dangerous ? Width : 3, tint, Exit, Gap);
            if (!Dangerous)
                WyrmArt.Light("FlareRing", Projectile.Center, tint, 0, .66f + (Delay - Age) * .045f);
        }
        return false;
    }
}
