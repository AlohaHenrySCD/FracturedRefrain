using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GunKatBombProj : NotebookShot
{
    private const float Radius = 136;
    protected override int Windup => 45;
    protected override int Lifetime => 68;
    private Vector2 Impact => Start + Aim;
    private Vector2 Path(float t) => Start + Aim * t - Vector2.UnitY * (800 * t * (1 - t));

    protected override void Step()
    {
        Projectile.Center = Path(Pencil.Unit(Age * BossPace.Speed / 36f));
        if (Age == Windup)
            Scraps(Impact, 22, 10);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.Distance(targetHitbox.Center.ToVector2(), Impact) < Radius;

    protected override void Draw()
    {
        if (!Live)
        {
            Span<Vector2> path = stackalloc Vector2[29];
            for (int i = 0; i < path.Length; i++)
                path[i] = Path(i / 28f);
            Pencil.SketchPolyline(path, Pencil.EaseOutCubic(Age / 20f), 1 - Pencil.SmoothStep((Age - 24) / 15f),
                Pencil.Draft, 2, true);
            Pencil.SketchRing(Impact, Radius, Guide, 1, Pencil.Lead, 3, Heat);
            Pencil.SketchScribbleFill(Impact, Radius, Guide, .32f + Heat * .22f, Pencil.Red);
            DrawSketchSprite(Age * .17f, 1 + Heat * .22f, trail: true, spin: .17f);
            Vector2 mark = Impact - Vector2.UnitY * (32 + 5 * MathF.Sin(Age * .44f));
            Pencil.SketchLine(mark - new Vector2(3, 30), mark - Vector2.UnitY * 10, Emergence, Emergence, Pencil.Red, 6);
            Pencil.SketchLine(mark, mark + Vector2.UnitY * 2, Emergence, Emergence, Pencil.Red, 7);
            return;
        }
        float t = (Age - Windup + 1) / 8f;
        Pencil.SketchRing(Impact, Radius, 1, FadeOut, Pencil.Red, 4);
        Pencil.SketchBurst(Impact, Radius * Pencil.EaseOutBack(t), Pencil.EaseOutCubic(t * 2), FadeOut, Pencil.Lead);
        Pencil.SketchBurst(Impact, Radius * .7f * Pencil.EaseOutCubic(t), 1, FadeOut, Pencil.Paper);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * .9f + Pencil.Jitter(i) * .1f;
            Vector2 puff = Impact + angle.ToRotationVector2() * (40 + t * 44);
            Pencil.SketchArc(puff, 15 + t * 8, angle - 2, 4.8f, Pencil.Unit(t), FadeOut * .72f, Pencil.Draft, 5);
        }
    }
}
