using System;
using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Shaders;
using Terraria.ID;

namespace FracturedRefrain.Common.VFX;

// One render-thread scratch strip. The stock drawers submit directly to the device inside the
// deferred world batch. Alpha-zero premultiplied sprites add light without a batch transition.
internal static class WyrmStripDrawer
{
    private const int Segments = 64;
    private static readonly VertexStrip Strip = new();
    private static readonly Vector2[] Points = new Vector2[Segments + 1];
    private static readonly float[] Angles = new float[Segments + 1];
    private static readonly VertexStrip.StripColorFunction ColorAt = t => tint * (taper ? 1 - t : 1);
    private static readonly VertexStrip.StripHalfWidthFunction WidthAt = t => halfWidth * (taper ? 1 - t * .95f : 1);
    private static Color tint;
    private static float halfWidth;
    private static bool taper;

    private static void Submit(string shader, Color color, float width, bool fade)
    {
        if (!GameShaders.Misc.TryGetValue(shader, out var effect) || effect == null)
            return;
        tint = color;
        tint.A = 0;
        halfWidth = width * .5f;
        taper = fade;
        Strip.PrepareStrip(Points, Angles, ColorAt, WidthAt, -Main.screenPosition, includeBacksides: true);
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        var textures = device.Textures;
        var samplers = device.SamplerStates;
        var (t0, t1, t2) = (textures[0], textures[1], textures[2]);
        var (s0, s1, s2) = (samplers[0], samplers[1], samplers[2]);
        try
        {
            effect.UseSaturation(-2f).UseOpacity(3f).Apply();
            Strip.DrawTrail();
        }
        finally
        {
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
            (textures[0], textures[1], textures[2]) = (t0, t1, t2);
            (samplers[0], samplers[1], samplers[2]) = (s0, s1, s2);
        }
    }

    internal static void DrawBeam(Vector2 a, Vector2 b, Color coreTint, float width, float progress, bool warning)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (warning)
        {
            WyrmArt.Dashes(Main.spriteBatch, a, b, Color.Lerp(coreTint, Color.White, progress * .65f), 2 + 2 * progress);
            WyrmArt.Light("SoulStar", a, coreTint, progress * 5, .4f + progress);
            return;
        }
        float angle = (b - a).ToRotation();
        for (int i = 0; i <= Segments; i++)
        {
            Points[i] = Vector2.Lerp(a, b, i / (float)Segments);
            Angles[i] = angle;
        }
        Submit("FlameLash", coreTint, width * 1.8f, false);
        WyrmArt.Line(Main.spriteBatch, a, b, coreTint * .8f, width);
        WyrmArt.Line(Main.spriteBatch, a, b, Color.White, width * .36f);
    }

    internal static void DrawRibbon(ReadOnlySpan<Vector2> pts, Color tint, float maxWidth)
    {
        if (Main.netMode == NetmodeID.Server || pts.Length < 2)
            return;
        for (int i = 0; i <= Segments; i++)
        {
            float f = i * (pts.Length - 1f) / Segments;
            int j = Math.Min((int)f, pts.Length - 2);
            Points[i] = Vector2.Lerp(pts[j], pts[j + 1], f - j);
            Angles[i] = (pts[j + 1] - pts[j]).ToRotation();
        }
        Submit("MagicMissile", tint, maxWidth, true);
    }

    internal static void DrawRing(Vector2 center, float radius, float width, Color tint, float gapAngle = 0, float gapWidth = 0)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        float start = gapAngle + gapWidth * .5f;
        float sweep = MathHelper.TwoPi - gapWidth;
        for (int i = 0; i <= Segments; i++)
        {
            float a = start + sweep * i / Segments;
            Points[i] = center + a.ToRotationVector2() * radius;
            Angles[i] = a + MathHelper.PiOver2;
        }
        Submit("LightDisc", tint, width * 1.55f, false);
        WyrmArt.Arc(Main.spriteBatch, center, radius, tint, width, start, sweep);
        if (width >= 8)
            WyrmArt.Arc(Main.spriteBatch, center, radius, Color.White, 4, start, sweep);
        if (gapWidth > 0)
        {
            WyrmArt.Light("SoulStar", Points[0], Color.White, start, .7f);
            WyrmArt.Light("SoulStar", Points[^1], Color.White, start + sweep, .7f);
        }
    }
}
