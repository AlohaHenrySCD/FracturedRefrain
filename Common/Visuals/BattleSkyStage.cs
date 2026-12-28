using System;
using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Visuals;

internal static class BattleSkyStage
{
    internal static void DrawVelvet(SpriteBatch batch, BattleSkyFrame frame, Texture2D plate, int brokenAt)
    {
        var cue = BattleSkyRules.Drapery((Act)frame.Phase, frame.Tick, brokenAt);
        // Grade the painted folds in their original pass. Never stack two full plates during a turn.
        Color tint = Color.Lerp(new Color(116, 204, 255), new Color(255, 225, 211), cue.Opening);
        tint = Color.Lerp(tint, new Color(255, 143, 127), cue.Falling);
        tint = Color.Lerp(tint, new Color(79, 152, 203), cue.Slack);
        batch.Draw(plate, frame.Plate, tint * frame.Opacity);

        // The light embroidery of the opening gives way to the two moving wings.
        if (cue.Opening > 0f)
            VelvetAtmosphere.Draw(batch, frame with { Opacity = frame.Opacity * cue.Opening * .84f });
        if (!ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom) ||
            !ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var silk) ||
            !ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            return;

        float size = Math.Min(frame.Height, frame.Width * .65f);
        float light = frame.Opacity * (1f - cue.Part) * (1f - .55f * cue.Slack);
        Color wash = Color.Lerp(new Color(59, 99, 217, 0), new Color(245, 128, 71, 0), cue.Opening);
        wash = Color.Lerp(wash, new Color(223, 37, 55, 0), cue.Falling);
        // The pair rock in opposition under the hem, then separate down the wings.
        for (int side = 0; side < 2; side++)
        {
            float beat = frame.Time * 1.25f + side * MathHelper.Pi;
            float edge = .085f + cue.Opening * (.07f + .043f * MathF.Sin(beat)) - .22f * cue.Part;
            float y = .11f + .033f * MathF.Cos(beat) + .18f * cue.Crossing + .62f * cue.Falling;
            Vector2 at = new(frame.Width * (side == 0 ? edge : 1f - edge), frame.Height * y);
            float pulse = light * (.19f + .049f * MathF.Cos(beat) + .055f * cue.Tension);
            batch.Draw(bloom, at, null, wash * pulse, 0f, bloom.Size() * .5f,
                new Vector2(.29f * size / bloom.Width, (.66f - .43f * cue.Opening) * size / bloom.Height),
                SpriteEffects.None, 0);
            if (cue.Opening > 0f)
                batch.Draw(star, at, null, new Color(255, 191, 132, 0) * (2f * pulse * cue.Opening),
                    .22f * MathF.Sin(beat), star.Size() * .5f, .1f * size / star.Width, SpriteEffects.None, 0);
        }

        if (cue.Crossing > 0f)
            DrawThreads(batch, frame, cue, silk, star, size, false, light * cue.Crossing);
        if (cue.Falling > 0f)
            DrawThreads(batch, frame, cue, silk, star, size, true, light * cue.Falling);
    }

    private readonly record struct Glint(Vector2 At, Color Tint, float Span);

    private static void DrawThreads(SpriteBatch batch, BattleSkyFrame frame, BattleSkyRules.Curtain cue,
        Texture2D silk, Texture2D star, float size, bool loose, float light)
    {
        int count = size < 660f ? 24 : 40;
        Span<Glint> glints = stackalloc Glint[count];
        int visible = 0;
        Vector2 head = silk.Size() * new Vector2(.86f, .5f);
        for (int i = 0; i < count; i++)
        {
            float seed = i * .618034f % 1f;
            // Keep neighbors spaced even after a long fight. Only the loose strands overtake each other.
            float speed = loose ? .26f + .059f * (i % 4) : .108f + .013f * (i % 2);
            float age = (frame.Time * speed + i / (float)count) % 1f;
            var path = BattleSkyRules.ThreadPath(cue, loose, i, age, seed);
            bool left = i % 2 == 0;
            Vector2 at = new((left ? path.Edge : 1f - path.Edge) * frame.Width, path.Y * frame.Height);
            float veil = MathHelper.SmoothStep(0f, 1f, Vector2.DistanceSquared(frame.Focus, at) / (.075f * size * size));
            float shine = MathF.Sin(MathF.PI * age) * light * veil;
            if (shine < .025f) continue;

            Color tint = loose
                ? Color.Lerp(new Color(228, 46, 69, 0), new Color(255, 173, 79, 0), seed)
                : i % 4 < 2 ? new Color(107, 207, 255, 0) : new Color(182, 115, 252, 0);
            float angle = MathF.Atan2(path.Dy * frame.Height, (left ? 1 : -1) * path.Dx * frame.Width);
            float length = loose ? .023f + .065f * age : .074f + .043f * seed;
            batch.Draw(silk, at, null, tint * ((loose ? .19f : .27f) * shine), angle, head,
                new Vector2(length * size / silk.Width, (.009f + .012f * seed) * size / silk.Height),
                SpriteEffects.None, 0);
            float pulse = (.32f + .17f * MathF.Cos(age * 12f + i)) * (loose ? .68f : 1f);
            glints[visible++] = new(at, tint * (shine * pulse), (.022f + .042f * seed) * size / star.Width);
        }

        // Finish all star heads in one texture run, without allocating particles or changing batch state.
        foreach (var point in glints[..visible])
            batch.Draw(star, point.At, null, point.Tint, 0f, star.Size() * .5f, point.Span, SpriteEffects.None, 0);
    }

    internal static void DrawFoundry(SpriteBatch batch, BattleSkyFrame frame, Texture2D plate)
    {
        Color grade = Color.Lerp(new Color(182, 223, 249), new Color(238, 172, 148), frame.Intensity);
        batch.Draw(plate, frame.Plate, grade * frame.Opacity);
        FoundryAtmosphere.Draw(batch, frame with { Opacity = frame.Opacity * .74f });
        if (!ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom)) return;

        // Steam echoes the hull ports only on entry. The existing furnace windows handle recurring salvos.
        Vector2 scale = new(frame.Plate.Width / 1672f, frame.Plate.Height / 940f);
        for (int port = 0; port < 3; port++)
        {
            var (age, pressure) = BattleSkyRules.Vent(frame.Phase, frame.Tick, port);
            if (pressure <= 0f) continue;
            Color tint = port switch
            {
                0 => new Color(102, 184, 218),
                1 => new Color(215, 152, 90),
                _ => new Color(221, 95, 56)
            };
            for (int side = 0; side < 2; side++)
            {
                var (x, y) = BattleSkyRules.Mouth(port, side == 0);
                Vector2 mouth = new(x, y);
                for (int i = 0; i < 3; i++)
                {
                    float rise = age * (1f - .25f * i);
                    Vector2 drift = new((side == 0 ? -1 : 1) * 65f * rise * rise, -145f * rise);
                    Vector2 at = frame.Plate.TopLeft() + (mouth + drift) * scale;
                    float diameter = 46 + 127 * rise;
                    batch.Draw(bloom, at, null, tint * (.17f * frame.Opacity * pressure), 0f, bloom.Size() * .5f,
                        diameter * scale / bloom.Size(), SpriteEffects.None, 0);
                }
            }
        }
    }
}
