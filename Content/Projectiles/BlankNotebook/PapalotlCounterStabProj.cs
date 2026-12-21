using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class PapalotlCounterStabProj : NotebookShot
{
    protected override int Windup => (int)Parameter;
    protected override int Lifetime => Windup + 26;
    protected override void Step() => Projectile.Center = Start + Aim * Math.Clamp((Age - Windup) * 115, 0, 2070);
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Start, Projectile.Center + Aim * 80, 23);

    protected override void Draw()
    {
        if (!Live)
            Pencil.Dash(Start, Start + Aim * 2150, Pencil.Red, 5);
        else
        {
            Pencil.Stroke(Start, Projectile.Center, 20, Pencil.Red);
            Sprite(Aim.ToRotation());
        }
    }
}
