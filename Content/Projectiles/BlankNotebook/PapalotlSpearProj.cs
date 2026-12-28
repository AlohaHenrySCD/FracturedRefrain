using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class PapalotlSpearProj : NotebookShot
{
    private NotebookFlight Flight => new(Windup, Book is { Bold: true } ? 60 : 94);
    protected override int Lifetime => Flight.Lifetime;
    private float Angle => Aim.ToRotation() + Age * .21f;
    private Vector2 Path(float t) => Start + Aim * (1230 * MathF.Sin(t * MathHelper.Pi)) +
        new Vector2(-Aim.Y, Aim.X) * (84 * MathF.Sin(t * MathHelper.TwoPi));

    private Vector2 Position(float age) => Path(Pencil.Unit(Flight.Travel(age) / Flight.Steps));
    protected override void Step() => Projectile.Center = Position(Age);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // A bold spear can travel 78 px and rotate .21 rad per tick. Sample the full
        // shaft every ~15 px, deriving previous poses from the path even on late join.
        for (int i = 0; i < (Age == Windup ? 1 : 6); i++)
        {
            float offset = i / 6f;
            Vector2 center = Position(Age - offset);
            Vector2 v = (Angle - offset * .21f).ToRotationVector2() * 55;
            if (Pencil.Touches(targetHitbox, center - v, center + v, 19))
                return true;
        }
        return false;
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
