using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungOrigamiBladeProj : NotebookShot
{
    internal const int FoldTime = 38;
    // Zero is a short dart from a tear. +/-1 are mirrored waves from the two wings.
    private bool Wing => Parameter != 0;
    protected override int Windup => Wing ? FoldTime : 28;
    private NotebookFlight Flight => new(Windup, Wing ? 82 : 46);
    protected override int Lifetime => Flight.Lifetime;
    private float T => Pencil.Unit(Flight.Travel(Age) / Flight.Steps);
    private Vector2 Path(float t)
    {
        float drift = Wing ? 82 * Parameter * MathF.Sin(t * MathHelper.TwoPi * 2) : 36 * MathF.Sin(t * MathHelper.Pi);
        return Start + Aim * (t * Flight.Steps * 26) + new Vector2(-Aim.Y, Aim.X) * drift;
    }
    private Vector2 Heading => (Path(T + .01f) - Path(T - .01f)).SafeNormalize(Aim);

    protected override void Step() => Projectile.Center = Path(T);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Projectile.Center - Heading * 24, Projectile.Center + Heading * 27, 18);

    protected override void Draw()
    {
        if (!Live)
        {
            int steps = Wing ? 76 : 44;
            Span<Vector2> wave = stackalloc Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
                wave[i] = Path(i / (float)steps);
            Pencil.SketchPolyline(wave, Guide, .86f, Pencil.Draft, 3, true, Heat);
            Pencil.Arrow(wave[^1], wave[^1] - wave[^2], Heat, 1, Pencil.Red);
        }
        else
        {
            Span<Vector2> curl = stackalloc Vector2[9];
            for (int i = 0; i < curl.Length; i++)
                curl[i] = Path(Math.Max(0, T - i / (float)Flight.Steps));
            Pencil.SketchPolyline(curl, 1, FadeOut * .65f, Pencil.Lead, 2);
        }
        DrawSketchSprite(Heading.ToRotation(), 1 + .07f * MathF.Sin(Age * .27f), Live ? 1 : .68f, Live);
    }
}
