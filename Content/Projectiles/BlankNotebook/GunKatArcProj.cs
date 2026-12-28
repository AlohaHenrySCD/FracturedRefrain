using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GunKatArcProj : NotebookShot
{
    private NotebookFlight Flight => new(Windup, Book is { Bold: true } ? 40 : 69);
    protected override int Lifetime => Flight.Lifetime;
    protected override void Step() =>
        Projectile.Center = Start + Aim * Flight.Travel(Age) * (Book is { Bold: true } ? 42 : 34);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Projectile.Center - Aim * 40, Projectile.Center + Aim * 40, 18);

    protected override void Draw()
    {
        if (!Live)
            Pencil.SketchDash(Start, Start + Aim * 2352, Guide, 1, Pencil.Draft, 3, Heat);
        else
        {
            Span<Vector2> path = stackalloc Vector2[12];
            Vector2 normal = new(-Aim.Y, Aim.X);
            for (int i = 0; i < path.Length; i++)
                path[i] = Projectile.Center - Aim * (i * 16) + normal * (Pencil.Jitter(i) * 12);
            Pencil.SketchPolyline(path, Pencil.Unit((Age - Windup) / 6f), FadeOut, Pencil.Lead, 4);
        }
        float flare = 1 - Pencil.Unit(Math.Abs(Age - Windup) / 8f);
        DrawSketchSprite(Aim.ToRotation(), 1 + flare * .32f, Live ? 1 : .55f, Live);
    }
}
