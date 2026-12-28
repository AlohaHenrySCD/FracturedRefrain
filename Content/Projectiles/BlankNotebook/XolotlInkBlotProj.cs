using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class XolotlInkBlotProj : NotebookShot
{
    private const float Radius = 97;
    protected override int Windup => 40;
    protected override int Lifetime => 143;
    private float Spread => .22f + .78f * Pencil.EaseOutBack((Age - Windup) / 14f);
    protected override void Step()
    {
        float t = Pencil.Unit(Age * BossPace.Speed / Windup);
        Projectile.Center = Start + Aim * t - Vector2.UnitY * (570 * t * (1 - t));
        if (Age == Windup)
            Scraps(Projectile.Center, 8, 5);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center) < Radius * Spread;

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Darkness, 105);
        target.AddBuff(BuffID.Slow, 36);
    }

    protected override void Draw()
    {
        if (!Live)
            Pencil.SketchRing(Start + Aim, Radius, Guide, 1, Pencil.Draft, 3, Heat);
        DrawSketchSprite(Age * .015f, 1.5f * Spread, .86f, !Live);
        if (!Live)
            return;
        Pencil.SketchRing(Projectile.Center, Radius * Spread, 1, FadeOut, Pencil.Lead);
        for (int i = 0; i < 7; i++)
        {
            float t = (Age + i * 11) % 37 / 37f;
            Vector2 edge = Projectile.Center + (i * .9f + .1f * Boil.X).ToRotationVector2() * (Radius * Spread);
            Pencil.SketchArc(edge - Vector2.UnitY * (t * 22), 3 + t * 9, 0, MathHelper.TwoPi, 1,
                (1 - t) * FadeOut, Pencil.Lead, 3);
        }
    }
}
