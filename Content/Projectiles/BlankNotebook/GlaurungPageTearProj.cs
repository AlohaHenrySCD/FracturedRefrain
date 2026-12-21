using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungPageTearProj : NotebookShot
{
    internal const int Trace = 40;
    private const int Segments = 48;
    protected override int Windup => Trace;
    protected override int Lifetime => Trace + 20;

    // The claw, cut, guide and blade origins all sample the same folded seam.
    internal static Vector2 Point(Vector2 start, Vector2 span, float progress)
    {
        float u = Pencil.Unit(progress) * Segments;
        int i = (int)u;
        static float Tooth(int k) => k == 0 || k >= Segments ? 0 : (k % 2 == 0 ? 1 : -1) * (7 + k * 17 % 11);
        return start + span * (u / Segments) + Vector2.UnitY * MathHelper.Lerp(Tooth(i), Tooth(i + 1), u - i);
    }

    protected override void Step()
    {
        Projectile.Center = Point(Start, Aim, Pencil.EaseInOutSine(Age / (float)Trace));
        if (Age != Trace)
            return;
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -.35f }, Start + Aim * .5f);
        Scraps(Projectile.Center, 12, 7);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Vector2 normal = new Vector2(-Aim.Y, Aim.X).SafeNormalize(Vector2.UnitY);
        for (int i = 0; i < 4; i++)
        {
            Vector2 origin = Point(Start, Aim, .14f + .24f * i);
            Vector2 direction = normal.RotatedBy((i - 1.5f) * .24f) * (i % 2 == 0 ? 1 : -1);
            Book.Fire<GlaurungOrigamiBladeProj>(origin, direction, 36, i * 3);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 previous = Start;
        for (int i = 1; i <= Segments; i++)
        {
            Vector2 next = Point(Start, Aim, i / (float)Segments);
            if (Pencil.Touches(targetHitbox, previous, next, 26))
                return true;
            previous = next;
        }
        return false;
    }

    protected override void Draw()
    {
        Span<Vector2> seam = stackalloc Vector2[Segments + 1];
        for (int i = 0; i <= Segments; i++)
            seam[i] = Point(Start, Aim, i / (float)Segments);
        if (!Live)
        {
            // Give the far end at least 28 ticks of warning before the claw reaches it.
            Pencil.SketchPolyline(seam, Pencil.EaseOutCubic(Age / 12f), .55f, Pencil.Paper, 2, true);
            Pencil.SketchPolyline(seam, Pencil.EaseInOutSine(Age / (float)Trace), 1, Pencil.Draft, 5, true, Heat);
            return;
        }
        float open = Pencil.EaseOutBack((Age - Trace + 1) / 6f);
        Pencil.SketchPolyline(seam, 1, FadeOut, Pencil.Paper, 32 * open);
        Pencil.SketchPolyline(seam, 1, FadeOut, Pencil.Lead, 23 * open);
        for (int i = 1; i < Segments; i += 2)
            DrawSketchSprite(Aim.ToRotation() - MathHelper.PiOver2, open, position: seam[i]);
    }
}
