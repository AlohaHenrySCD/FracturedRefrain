using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GunKatBombProj : NotebookShot
{
    protected override int Windup => 62;
    protected override int Lifetime => 76;
    private Vector2 Impact => Start + Aim;
    protected override void Step() => Projectile.Center = Vector2.Lerp(Start, Impact, Math.Min(1, Age / 30f));

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Impact - Vector2.UnitX * 149, Impact + Vector2.UnitX * 149, 24) ||
        Pencil.Touches(targetHitbox, Impact - Vector2.UnitY * 149, Impact + Vector2.UnitY * 149, 24);

    protected override void Draw()
    {
        for (int i = 0; i < 2; i++)
        {
            Vector2 v = (i == 0 ? Vector2.UnitX : Vector2.UnitY) * 149;
            if (Live)
                Pencil.Stroke(Impact - v, Impact + v, 24);
            else
                Pencil.Dash(Impact - v, Impact + v);
        }
        if (!Live)
            Pencil.Ring(Impact, 20 + (62 - Age), Pencil.Red, dotted: true);
        Sprite(Age * .08f);
    }
}
