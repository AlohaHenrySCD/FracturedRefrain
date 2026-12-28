using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class PapalotlCounterStabProj : NotebookShot
{
    protected override int Windup => (int)Parameter;
    protected override int Lifetime => Windup + 30;
    protected override void Step() => Projectile.Center = Start + Aim * Math.Clamp((Age - Windup) * BossPace.Speed * 115, 0, 2070);
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Start, Projectile.Center + Aim * 80, 23);

    protected override void Draw()
    {
        if (!Live)
            Pencil.SketchLine(Start, Start + Aim * 2150, Pencil.EaseOutCubic(Age / (Windup - 5f)), 1, Pencil.Red, 5, Heat);
        else
            for (int i = 0; i < 12; i++)
                Pencil.SketchLine(Vector2.Lerp(Start, Projectile.Center, i / 12f),
                    Vector2.Lerp(Start, Projectile.Center, (i + 1) / 12f), 1, FadeOut, Pencil.Red, 4 + 1.7f * i);
        DrawSketchSprite(Aim.ToRotation(), opacity: Live ? 1 : .55f, trail: Live);
    }
}
