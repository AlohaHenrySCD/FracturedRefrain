using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungClawSlashProj : NotebookShot
{
    internal const int Drop = 34;
    private const float Radius = 104;
    protected override int Windup => Drop;
    private NotebookFlight Flight => new(Windup, 36);
    protected override int Lifetime => Flight.Lifetime;
    private Vector2 Direction(int i) => Aim.RotatedBy(i * .82f);
    private Vector2 Wave(int i) => Start + Direction(i) * (64 + Flight.Travel(Age) * 20);

    protected override void Step()
    {
        if (Age == Drop)
            Scraps(Start, 25, 10, true);
    }

    // The crescent's spine bows forward at its middle and tapers at both tips.
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < Drop + 6 && Vector2.Distance(targetHitbox.Center.ToVector2(), Start) < Radius)
            return true;
        for (int i = -1; i <= 1; i++)
        {
            Vector2 center = Wave(i), axis = Direction(i);
            Vector2 normal = new(-axis.Y, axis.X);
            Vector2 previous = center - normal * 54 - axis * 23;
            for (int j = 1; j <= 8; j++)
            {
                float t = j / 4f - 1;
                Vector2 next = center + normal * (54 * t) + axis * (19 - 42 * t * t);
                if (Pencil.Touches(targetHitbox, previous, next, 24))
                    return true;
                previous = next;
            }
        }
        return false;
    }

    protected override void Draw()
    {
        if (!Live)
        {
            Pencil.SketchRing(Start, Radius, Guide, 1, Pencil.Lead, 4, Heat, Age * .08f);
            Pencil.SketchRing(Start, Radius + 55 * (1 - Guide), Guide, .57f, Pencil.Draft, 3, Heat, -Age * .11f);
            Pencil.SketchScribbleFill(Start, Radius, Guide, .48f, Pencil.Lead);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 axis = Direction(i);
                Pencil.SketchDash(Start + axis * Radius, Start + axis * 764, Guide, .8f, Pencil.Draft, 3, Heat);
                Vector2 print = Start + new Vector2(i * 30, 9 - 12 * Math.Abs(i));
                Pencil.SketchArc(print - Vector2.UnitX * 42, 46, -1, 2, Guide, .9f, Pencil.Red, 7, Heat);
            }
            return;
        }
        float t = (Age - Drop) / 12f;
        Pencil.SketchBurst(Start, Radius, 1, 1 - Pencil.SmoothStep(t), Pencil.Lead);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 axis = Direction(i);
            for (int j = 2; j >= 0; j--)
                DrawSketchSprite(axis.ToRotation(), opacity: (1 - .34f * j) * (.65f + .35f * Pencil.EaseOutCubic(t)),
                    position: Wave(i) - axis * (18 * j));
        }
    }
}
