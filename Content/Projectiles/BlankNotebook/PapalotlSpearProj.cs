using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class PapalotlSpearProj : NotebookShot
{
    protected override int Lifetime => Book is { Bold: true } ? 102 : 136;
    private float Angle => Aim.ToRotation() + Age * .21f;
    private Vector2 Path(float t) => Start + Aim * (1230 * MathF.Sin(t * MathHelper.Pi)) +
        new Vector2(-Aim.Y, Aim.X) * (84 * MathF.Sin(t * MathHelper.TwoPi));

    protected override void Step() =>
        Projectile.Center = Path(Pencil.Unit((Age - Windup) / (Lifetime - Windup - 10f)));

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 v = Angle.ToRotationVector2() * 55;
        return Pencil.Touches(targetHitbox, Projectile.Center - v, Projectile.Center + v, 19);
    }

    protected override void Draw()
    {
        if (!Live)
        {
            Span<Vector2> path = stackalloc Vector2[81];
            for (int i = 0; i < path.Length; i++)
                path[i] = Path(i / 80f);
            Pencil.SketchPolyline(path, Guide, .88f, Pencil.Draft, 3, true, Heat);
            for (int i = 0; i < 2; i++)
            {
                float t = .26f + .5f * i;
                Pencil.Arrow(Path(t), Path(t) - Path(t - .02f), Pencil.Unit((Guide - t) * 12), 1, Pencil.Red);
            }
        }
        else
            Pencil.SketchArc(Projectile.Center, 55, Angle, -1.7f, 1, FadeOut * .8f, Pencil.Paper);
        DrawSketchSprite(Angle, .7f + FadeOut * .3f, Live ? 1 : .62f, Live, .21f);
    }
}
