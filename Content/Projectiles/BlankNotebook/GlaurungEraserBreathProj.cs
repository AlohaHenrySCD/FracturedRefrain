using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungEraserBreathProj : NotebookShot
{
    internal const int Inhale = 45;
    private const int Sweep = 90;
    private const float Arc = 55 * MathHelper.Pi / 180, Width = 118, Range = 2300;
    protected override int Lifetime => Inhale + Sweep + 10;
    protected override int Windup => Inhale;
    private float Turn => Arc * Parameter;
    internal static float SweepOffset(int age, float side) =>
        Arc * side * (Pencil.Unit((age - Inhale) / (float)Sweep) - .5f);
    private Vector2 Direction => Aim.RotatedBy(SweepOffset(Age, Parameter));
    private float Length => Range * Pencil.EaseOutCubic((Age - Inhale + 1) / 12f) * FadeOut;
    private Vector2 End => Start + Direction * Length;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Start, End, Width);

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        target.AddBuff(ModContent.BuffType<FadedDraftBuff>(), 240);

    protected override void Step()
    {
        if (Live && Main.netMode != NetmodeID.Server && Age % 2 == 0)
            Scraps(Vector2.Lerp(Start, End, Main.rand.NextFloat()), 3, 4);
    }

    private void Fan(Vector2 axis, Vector2 normal)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = Start + normal * (side * Width / 2);
            Pencil.SketchDash(edge, edge + axis * Range, Guide, 1, Pencil.Draft, 4, Heat);
        }
        Vector2 last = axis.RotatedBy(Turn);
        Pencil.SketchDash(Start, Start + last * Range, Guide, .54f, Pencil.Draft);
        for (int i = 1; i <= 4; i++)
        {
            float radius = 285 + i * 280;
            Pencil.SketchArc(Start, radius, axis.ToRotation(), Turn, Guide, .75f, Pencil.Red, 3, Heat, true);
            Pencil.Arrow(Start + last * radius, last.RotatedBy(Parameter * MathHelper.PiOver2), Heat, 1, Pencil.Red);
        }
        for (int i = 0; i < 4; i++)
            Pencil.SketchArc(Start, 114 - 82 * Guide + 6 * i, i * 1.57f + Age * .16f, 2.3f, Emergence, 1, Pencil.Lead, 5);
    }

    protected override void Draw()
    {
        Vector2 axis = Direction, normal = new(-axis.Y, axis.X);
        if (!Live)
        {
            Fan(axis, normal);
            return;
        }
        Pencil.Line(Start, End, Pencil.Paper * FadeOut, Width);
        Span<Vector2> foam = stackalloc Vector2[65];
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < foam.Length; i++)
                foam[i] = Vector2.Lerp(Start, End, i / 64f) + normal * (side * Width / 2 + 4 * MathF.Sin(i * 1.4f - Age * .5f));
            Pencil.SketchPolyline(foam, 1, FadeOut, Color.White, 8);
        }
        for (int i = Age * 17 % 104; i < Length; i += 104)
        {
            float phase = i * .027f - Age * .14f;
            Vector2 puff = Start + axis * i + normal * (21 * MathF.Sin(phase));
            Pencil.SketchArc(puff, 24 + 7 * MathF.Sin(phase), phase, 4, 1, FadeOut * .6f, Color.White, 6);
            DrawSketchSprite(axis.ToRotation() + .14f * MathF.Cos(phase), position: puff);
        }
    }
}
