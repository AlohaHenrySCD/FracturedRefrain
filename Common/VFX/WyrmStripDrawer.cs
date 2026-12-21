using System;
using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VFX;

// RGB with zero alpha adds light in the existing premultiplied world batch.
internal static class WyrmStripDrawer
{
    internal static void DrawSegment(SpriteBatch batch, Vector2 a, Vector2 b, Color color, float width,
        bool additive = true)
    {
        if (Main.netMode == NetmodeID.Server || a == b)
            return;
        Vector2 delta = b - a;
        Texture2D ribbon = WyrmArt.Texture("BeamRibbon");
        if (additive)
            color.A = 0;
        // Overlap the complementary 16 px cosine shoulders of consecutive 64 px sprites.
        float length = delta.Length();
        float span = length > 80 ? 64 : 48;
        batch.Draw(ribbon, (a + b) * .5f - Main.screenPosition, null, color, delta.ToRotation(),
            ribbon.Size() * .5f, new Vector2(length / span, width / ribbon.Height), SpriteEffects.None, 0);
    }

    private static Color Hot(Color tint, float mix) =>
        Color.Lerp(tint, Color.White * (tint.A / 255f), mix);

    internal static void DrawBeam(Vector2 a, Vector2 b, Color coreTint, float width, float progress, bool warning)
    {
        if (Main.netMode == NetmodeID.Server || a == b)
            return;
        if (warning)
        {
            float pulse = .5f + .5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 15);
            WyrmArt.Dashes(Main.spriteBatch, a, b, Hot(coreTint, progress * .65f), 2.5f + 2.5f * progress);
            WyrmArt.Light("SoulStar", a, coreTint, progress * 5, .4f + progress * .7f + pulse * .24f);
            return;
        }

        // Crop the shoulders on long beams so even a screen-wide ray ends at its anchors.
        Texture2D beam = WyrmArt.Texture("BeamRibbon");
        Vector2 delta = b - a;
        float length = delta.Length();
        Rectangle source = length > 80 ? new Rectangle(16, 0, 32, 64) : beam.Bounds;
        Vector2 midpoint = (a + b) * .5f - Main.screenPosition;
        float rotation = delta.ToRotation();
        float scaleX = length / source.Width;
        Layer(coreTint * .42f, width * 2.4f);
        Layer(coreTint * .95f, width * 1.15f);
        Layer(Hot(coreTint, .85f), width * .38f);
        WyrmArt.Light("SoftGlow", a, coreTint * .52f, 0, width / 22);
        WyrmArt.Light("SoftGlow", b, coreTint * .52f, 0, width / 22);

        void Layer(Color color, float height)
        {
            color.A = 0;
            Main.spriteBatch.Draw(beam, midpoint, source, color, rotation, source.Size() * .5f,
                new Vector2(scaleX, height / beam.Height), SpriteEffects.None, 0);
        }
    }

    internal static void DrawRibbon(ReadOnlySpan<Vector2> pts, Color tint, float maxWidth)
    {
        if (Main.netMode == NetmodeID.Server || pts.Length < 2)
            return;
        Color hot = Hot(tint, .78f);
        for (int i = 0; i < pts.Length - 1; i++)
        {
            // Fast projectiles can travel several trail widths in one update.
            int steps = Math.Clamp((int)MathF.Ceiling(Vector2.Distance(pts[i], pts[i + 1]) / 14), 1, 3);
            Vector2 a = pts[i];
            for (int j = 0; j < steps; j++)
            {
                Vector2 b = Vector2.Lerp(pts[i], pts[i + 1], (j + 1f) / steps);
                float t = 1 - (i + j / (float)steps) / (pts.Length - 1);
                float width = maxWidth * (.1f + .9f * t);
                DrawSegment(Main.spriteBatch, a, b, tint * (.8f * t), width);
                DrawSegment(Main.spriteBatch, a, b, hot * (.85f * t), width * .32f);
                a = b;
            }
        }
    }

    internal static void DrawTrail(Projectile shot, Color tint, float width)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Span<Vector2> path = stackalloc Vector2[shot.oldPos.Length];
        int count = 0;
        foreach (Vector2 pos in shot.oldPos)
        {
            if (pos == Vector2.Zero)
                break;
            path[count++] = pos + shot.Size * .5f;
        }
        DrawRibbon(path[..count], tint, width);
    }

    internal static void DrawSlash(Vector2 center, float radius, float rotation, float spanScale, Color color, bool flip)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        // The right-facing crescent has a (108, 60) elliptical crest about (12, 64).
        Texture2D slash = WyrmArt.Texture("SlashCrescent");
        Vector2 origin = new(12, 64);
        Vector2 scale = new(radius / 108, radius * spanScale / 60);
        SpriteEffects effect = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color aura = color * .72f;
        Color body = Hot(color, .28f);
        Color edge = Hot(color, .88f);
        aura.A = body.A = edge.A = 0;
        Main.spriteBatch.Draw(slash, center - Main.screenPosition, null, aura, rotation, origin,
            scale * new Vector2(1.06f, 1.12f), effect, 0);
        Main.spriteBatch.Draw(slash, center - Main.screenPosition, null, body, rotation, origin, scale, effect, 0);
        Main.spriteBatch.Draw(slash, center - Main.screenPosition, null, edge, rotation, origin,
            scale * new Vector2(.985f, .92f), effect, 0);
    }

    internal static void DrawRing(Vector2 center, float radius, float width, Color tint,
        float gapAngle = 0, float gapWidth = 0, bool markGap = true)
    {
        if (Main.netMode == NetmodeID.Server || radius <= 0 || width <= 0 || gapWidth >= MathHelper.TwoPi)
            return;

        float start = gapAngle + gapWidth * .5f;
        float sweep = MathHelper.TwoPi - gapWidth;
        // Keep the tangent within .14 px of the circle halfway between samples.
        int count = Math.Max(12, (int)MathF.Ceiling(sweep * MathF.Sqrt(radius / 1.1f)));
        float step = sweep / count;
        Texture2D arc = WyrmArt.Texture("ShockwaveArc");
        // The crest is at v=.25. Adjacent cosine shoulders sum to one at 1.35x spacing.
        Vector2 origin = new(arc.Width * .5f, arc.Height * .25f);
        Vector2 screen = center - Main.screenPosition;
        float scaleX = radius * step * 1.35f / arc.Width;

        // Callers fade all four channels together. Fade the white ridge and markers too.
        Color white = Color.White * (tint.A / 255f);
        Color hot = Color.Lerp(tint, white, .82f);
        if (gapWidth > 0 && markGap)
        {
            DrawEnd(start);
            DrawEnd(start + sweep);
        }

        // Weapon bursts shrink through the thin-ring threshold as they fade.
        float strength = MathHelper.SmoothStep(0, 1, (width - 4.5f) / 3.5f);
        bool thin = width <= 4.5f;
        float height = thin ? Math.Max(8, width * 2.6f) : Math.Max(11.7f, width * 1.25f);
        Vector2 bodyScale = new(scaleX, height / arc.Height);
        Vector2 crestScale = new(scaleX, Math.Max(6, width * .42f) / arc.Height);

        // Tangents converge inside the ring. Average two intervals at half intensity
        // across the wake to avoid radial spokes, especially near the explosion.
        float lag = Math.Min(width * .22f, radius * .12f);
        float wakeHeight = Math.Min(width * 2.8f, radius * .9f);
        float wakeRadius = radius - lag - wakeHeight * .1f;
        Vector2 wakeScale = new(2 * scaleX * wakeRadius / radius, wakeHeight / arc.Height);
        Color wake = Color.Lerp(tint, white, .18f) * (.45f * .5f * strength);
        Color crest = hot * (.90f * strength);
        Color body = tint * (1 - .08f * strength);
        wake.A = crest.A = body.A = 0;
        for (int i = 0; i < count; i++)
        {
            float angle = start + (i + .5f) * step;
            Vector2 normal = angle.ToRotationVector2();
            Vector2 point = screen + normal * radius;
            float rotation = angle + MathHelper.PiOver2;
            if (!thin)
                Draw(point - normal * lag, rotation, wake, wakeScale);
            Draw(point, rotation, body, bodyScale);
            if (!thin)
                Draw(point, rotation, crest, crestScale);
        }

        void Draw(Vector2 at, float rotation, Color color, Vector2 scale) =>
            Main.spriteBatch.Draw(arc, at, null, color, rotation, origin, scale, SpriteEffects.None, 0);

        void DrawEnd(float angle)
        {
            Vector2 at = center + angle.ToRotationVector2() * radius;
            WyrmArt.Light("SoftGlow", at, tint * .68f, 0, .86f);
            WyrmArt.Light("SoulStar", at, hot, angle, .55f);
        }
    }
}
