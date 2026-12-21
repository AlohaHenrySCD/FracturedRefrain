using System;
using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

internal enum RuneMode { Burst, Seal, Gate }

public sealed class WeaveRuneSigil : WyrmHazard
{
    private RuneMode Mode => (RuneMode)(int)Projectile.ai[0];
    private int Delay => Mode == RuneMode.Burst ? 54 : (int)Projectile.ai[1];
    protected override int Duration => Delay + (Mode == RuneMode.Gate ? 4 : 13);
    protected override bool Stationary => true;
    protected override bool Dangerous => Mode != RuneMode.Gate && Age >= Delay;
    private float Radius => Mode switch
    {
        RuneMode.Seal => 235 + Math.Max(0, Delay - 30 - Age) * 3,
        RuneMode.Gate => 54,
        _ => 68
    };
    private float Exit => Projectile.ai[2] < 0 ? MathHelper.Pi : 0;
    private const float Gap = .52f;
    private const float Width = 20;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Dangerous)
            return false;
        if (Mode == RuneMode.Burst)
            return WyrmArt.Band(targetHitbox, Projectile.Center, 0, Radius * 2);
        float angle = (targetHitbox.Center.ToVector2() - Projectile.Center).ToRotation();
        return Math.Abs(MathHelper.WrapAngle(angle - Exit)) >= Gap &&
            WyrmArt.Band(targetHitbox, Projectile.Center, Radius, Width);
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server && Age == Delay)
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(2), 24);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color tint = WyrmArt.Soul(2);
        var tex = TextureAssets.Projectile[Type].Value;
        if (Mode != RuneMode.Seal)
            Main.spriteBatch.Draw(tex, Projectile.Center - Main.screenPosition, null,
                Dangerous ? Color.White : tint * .85f, Age * .055f, tex.Size() / 2, Radius * 2 / tex.Width, 0, 0);
        float gap = Mode == RuneMode.Seal ? Gap : 0;
        WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Radius, tint, Dangerous ? Width : 3, Exit + gap, MathHelper.TwoPi - gap * 2);
        if (Dangerous || Mode == RuneMode.Gate)
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Radius, Color.White, 4, Exit + gap, MathHelper.TwoPi - gap * 2);
        else if (Mode == RuneMode.Burst)
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Radius * Age / Delay, Color.Lavender, 2);
        return false;
    }
}
