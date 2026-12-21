using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.BlankNotebook;

// Coordinates are world pixels. Only the drawn strokes wobble, never the attack plan.
internal sealed class Pencil : ModSystem
{
    internal static readonly Color Draft = new(206, 205, 196);
    internal static readonly Color Paper = new(255, 249, 223);
    internal static readonly Color Lead = new(43, 39, 45);
    internal static readonly Color Red = new(226, 51, 58);

    internal static float Unit(float t) => Math.Clamp(t, 0, 1);
    internal static float EaseOutCubic(float t) => 1 - MathF.Pow(1 - Unit(t), 3);
    internal static float EaseInOutSine(float t) => .5f - .5f * MathF.Cos(Unit(t) * MathHelper.Pi);
    internal static float SmoothStep(float t) => MathHelper.SmoothStep(0, 1, Unit(t));
    internal static float EaseOutBack(float t)
    {
        float x = Unit(t) - 1;
        return 1 + x * x * (2.7f * x + 1.7f);
    }

    internal static float Jitter(int index)
    {
        uint n = unchecked((uint)index * 2654435761u + (uint)(Main.GameUpdateCount / 5) * 2246822519u);
        n = unchecked((n ^ (n >> 16)) * 3266489917u);
        return (n >> 16) / 32768f - 1;
    }

    // Created lazily on the render thread. A grainy edge and a dense core survive point sampling.
    private static Texture2D brush;
    private static Texture2D CreateBrush()
    {
        Texture2D texture = new(Main.instance.GraphicsDevice, 32, 8);
        Color[] pixels = new Color[32 * 8];
        for (int i = 0; i < pixels.Length; i++)
        {
            float edge = MathF.Abs(i / 32 - 3.5f) / 3.5f;
            pixels[i] = Color.White * (1 - edge * edge * (.35f + .32f * MathF.Sin(i * 7.31f)));
        }
        texture.SetData(pixels);
        return texture;
    }

    public override void Unload()
    {
        if (brush is { } texture)
            Main.QueueMainThreadAction(texture.Dispose);
        brush = null;
    }

    internal static void Line(Vector2 a, Vector2 b, Color ink, float width = 3)
    {
        if (ink.A == 0 || width <= 0 || a == b)
            return;
        Vector2 d = b - a;
        Main.spriteBatch.Draw(brush ??= CreateBrush(), a - Main.screenPosition, null, ink,
            d.ToRotation(), new Vector2(0, 4), new Vector2((d.Length() + 1) / 32, width / 8), SpriteEffects.None, 0);
    }

    private static void Stroke(Vector2 a, Vector2 b, Color color, float width, float opacity, int seed)
    {
        float wobble = Jitter(seed);
        Vector2 shift = new(wobble, Jitter(seed + 9));
        Color edge = color.R > 160 && color.G > 130 ? Lead : Paper;
        Line(a, b, edge * (.86f * opacity), width + 3);
        Line(a, b, color * opacity, width * (1 + wobble * .13f));
        Line(a + shift * 2, b - shift, color * (.4f * opacity), width * .5f);
    }

    internal static void Tip(Vector2 point, float opacity)
    {
        Line(point - Vector2.UnitX * 4, point + Vector2.UnitX * 4, Lead * opacity, 9);
        Line(point - Vector2.UnitX * 2, point + Vector2.UnitX * 2, Paper * opacity, 5);
    }

    internal static void SketchPolyline(ReadOnlySpan<Vector2> path, float progress, float opacity = 1,
        Color? ink = null, float width = 3, bool dashed = false, float heat = 0)
    {
        if (progress <= 0 || opacity <= 0 || path.Length < 2)
            return;
        float end = Unit(progress) * (path.Length - 1);
        Color color = Color.Lerp(ink ?? Lead, Red, heat * .8f);
        int seed = (int)path[0].X / 64 + (int)path[0].Y / 64 * 7;
        Vector2 a = path[0];
        for (int i = 0; i < end; i++)
        {
            Vector2 b = path[i + 1];
            if (i + 2 < path.Length)
                b += new Vector2(Jitter(seed + i), Jitter(seed - i)) * (1.35f + heat);
            float part = Math.Min(1, end - i);
            Vector2 stop = Vector2.Lerp(a, b, dashed ? Math.Min(.64f, part) : part);
            Stroke(a, stop, color, width + 1.6f * heat, opacity, seed + i);
            if (part < 1 || progress < 1 && i + 1 == end)
                Tip(Vector2.Lerp(a, b, part), opacity);
            a = b;
        }
    }

    internal static void SketchLine(Vector2 a, Vector2 b, float progress, float opacity = 1,
        Color? ink = null, float width = 3, float heat = 0, bool dashed = false)
    {
        int count = Math.Clamp((int)(Vector2.Distance(a, b) / (dashed ? 25 : 36)), 1, 128);
        Span<Vector2> points = stackalloc Vector2[count + 1];
        for (int i = 0; i <= count; i++)
            points[i] = Vector2.Lerp(a, b, i / (float)count);
        SketchPolyline(points, progress, opacity, ink, width, dashed, heat);
    }

    internal static void SketchDash(Vector2 a, Vector2 b, float progress, float opacity = 1,
        Color? ink = null, float width = 3, float heat = 0) =>
        SketchLine(a, b, progress, opacity, ink ?? Draft, width, heat, true);

    internal static void Arrow(Vector2 tip, Vector2 direction, float progress, float opacity, Color ink)
    {
        Vector2 shaft = direction.SafeNormalize(Vector2.UnitX) * 30;
        SketchLine(tip - shaft.RotatedBy(.52), tip, progress, opacity, ink, 4);
        SketchLine(tip - shaft.RotatedBy(-.52), tip, progress, opacity, ink, 4);
    }

    internal static void SketchArc(Vector2 center, float radius, float start, float sweep, float progress,
        float opacity = 1, Color? ink = null, float width = 3, float heat = 0, bool dashed = false)
    {
        if (radius <= 0 || progress <= 0)
            return;
        int count = Math.Clamp((int)(Math.Abs(sweep) * radius / 15), 8, 64);
        Span<Vector2> points = stackalloc Vector2[count + 1];
        for (int i = 0; i <= count; i++)
            points[i] = center + (start + sweep * i / count).ToRotationVector2() * radius;
        SketchPolyline(points, progress, opacity, ink, width, dashed, heat);
    }

    internal static void SketchRing(Vector2 center, float radius, float progress, float opacity = 1,
        Color? ink = null, float width = 3, float heat = 0, float angle = -MathHelper.PiOver2)
    {
        SketchArc(center, radius, angle, 6.55f, progress, opacity, ink, width, heat);
        SketchArc(center, radius + 3, angle - .1f, 6.48f, Unit(progress * 1.12f - .12f),
            opacity * .55f, ink, width * .52f, heat);
    }

    internal static void SketchScribbleFill(Vector2 center, float radius, float progress, float opacity,
        Color ink, bool reverse = false)
    {
        Vector2 axis = new(.7071f, reverse ? -.7071f : .7071f);
        Vector2 slash = new(-axis.Y, axis.X);
        int count = Math.Clamp((int)(radius / 6), 5, 32);
        for (int i = 0; i < count && i < progress * count; i++)
        {
            float d = radius * (2 * (i + .5f) / count - 1);
            Vector2 middle = center + axis * d;
            Vector2 half = slash * MathF.Sqrt(Math.Max(0, radius * radius - d * d));
            Line(middle - half, middle + half * (2 * Unit(progress * count - i) - 1),
                ink * opacity, 2.6f + Jitter(i));
        }
    }

    internal static void SketchBurst(Vector2 center, float radius, float progress, float opacity, Color ink)
    {
        Span<Vector2> star = stackalloc Vector2[35];
        for (int i = 0; i < star.Length - 1; i++)
        {
            float angle = i * MathHelper.TwoPi / 34 + Jitter(i + 54) * .06f;
            star[i] = center + angle.ToRotationVector2() * radius * ((i % 2 == 0 ? .97f : .65f) + Jitter(i) * .09f);
        }
        star[^1] = star[0];
        SketchPolyline(star, progress, opacity, ink, 5);
        SketchScribbleFill(center, radius * .77f, progress, opacity * .52f, ink);
    }

    internal static bool Touches(Rectangle box, Vector2 a, Vector2 b, float width)
    {
        float point = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), a, b, width, ref point);
    }
}
