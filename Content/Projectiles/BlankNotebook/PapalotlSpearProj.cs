using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class PapalotlSpearProj : NotebookShot
{
    protected override int Lifetime => Book is { Bold: true } ? 102 : 126;
    private float Angle => Aim.ToRotation() + Age * .21f;
    protected override void Step() => Projectile.Center = Start +
        Aim * (Live ? MathF.Sin((Age - Windup) * MathHelper.Pi / (Lifetime - Windup)) * 1230 : 0);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 v = Angle.ToRotationVector2() * 55;
        return Pencil.Touches(targetHitbox, Projectile.Center - v, Projectile.Center + v, 19);
    }

    protected override void Draw()
    {
        if (!Live)
            Pencil.Dash(Start, Start + Aim * 1230);
        else
            Sprite(Angle);
    }
}
