using System;
using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Visuals;

internal static class VelvetAtmosphere
{
    // Embroidered points on the 1664 x 936 plate.
    private static readonly Point[] Stitches =
    [
        new(95, 94), new(247, 159), new(318, 112), new(445, 144), new(533, 171), new(661, 105),
        new(745, 94), new(802, 113), new(896, 70), new(948, 60), new(1098, 147), new(1156, 53),
        new(1268, 18), new(1404, 64), new(1549, 194), new(1611, 45)
    ];

    internal static void Draw(SpriteBatch batch, BattleSkyFrame frame)
    {
        if (Main.netMode == NetmodeID.Server || frame.Opacity <= 0f ||
            !ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom) ||
            !ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D silk) ||
            !ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
            return;

        Act act = (Act)frame.Phase;
        float t = frame.Time;
        float weave = act switch
        {
            Act.Stitch or Act.Curtain => MathHelper.SmoothStep(0f, 1f, frame.Tick / (float)TailorRules.Weave),
            Act.Sever => MathHelper.SmoothStep(1f, 0f, frame.Tick / 15f),
            Act.Shatter => 1f,
            _ => 0f
        };
        // A broken knot lets the embroidery droop. Only the final parting pulls it offscreen.
        float drop = act == Act.Stunned ? MathF.Sin(MathHelper.Pi * Math.Clamp(frame.Tick / 150f, 0f, 1f)) : 0f;
        float part = act == Act.Shatter ? MathHelper.SmoothStep(0f, 1f, frame.Tick / 36f) : 0f;
        float light = frame.Opacity * (1f - part) * (.68f + .23f * frame.Intensity + .09f * weave);
        Color wine = Color.Lerp(new Color(183, 33, 99, 0), new Color(66, 83, 184, 0), drop);
        Color gold = Color.Lerp(new Color(255, 171, 99, 0), new Color(133, 223, 255, 0), drop);
        Vector2 screen = new(frame.Width, frame.Height);
        float size = MathF.Min(frame.Height, frame.Width * .65f);

        // Keep each texture in one run. The two low waves slip past the painted folds.
        Vector2 origin = new(bloom.Width * .5f, bloom.Height * .5f);
        for (int i = 0; i < 12; i++)
        {
            float phase = t * .66f + i * 1.72f;
            float x = (i + .5f) / 12f + .028f * MathF.Sin(phase);
            float y = .076f + .033f * MathF.Cos(phase * .64f + i) + .027f * drop;
            float glow = .29f + .19f * MathF.Cos(phase) + .12f * weave;
            batch.Draw(bloom, screen * new Vector2(x, y), null, wine * (glow * light),
                .39f * MathF.Cos(phase + i), origin, new Vector2(.36f * frame.Width / bloom.Width,
                    .225f * size / bloom.Height), SpriteEffects.None, 0f);
        }

        // The luminous heads stay in the upper hem. Only the fine tapered ends hang free.
        origin = new Vector2(silk.Width * .87f, silk.Height * .5f);
        for (int i = 0; i < 32; i++)
        {
            float u = (i + .5f) / 32f;
            float sway = MathF.Sin(1.08f * t + u * 15f);
            float wave = MathF.Cos(.85f * t - u * 20f);
            float x = u + .017f * wave + (u - .5f) * part;
            float y = .061f + .031f * sway + .02f * wave;
            float length = .126f + .061f * wave + .035f * MathF.Sin(i * 7.6f) + .049f * drop;
            float tilt = (u - .5f) * (.54f + .52f * weave) + .29f * sway;
            Color tint = i % 3 == 0 ? gold : wine;
            batch.Draw(silk, screen * new Vector2(x, y), null, tint * (light * (.26f + .14f * wave)),
                tilt - MathHelper.PiOver2, origin, new Vector2(length * size / silk.Width,
                    (.027f + .019f * sway) * size / silk.Height), SpriteEffects.None, 0f);
        }

        // Pin the running golden highlights to the painted thread, including camera drift and cropping.
        origin = new Vector2(star.Width * .5f, star.Height * .5f);
        foreach (Point stitch in Stitches)
        {
            float u = stitch.X / 1664f;
            Vector2 p = new(frame.Plate.X + u * frame.Plate.Width, frame.Plate.Y + stitch.Y / 936f * frame.Plate.Height);
            float glimmer = .5f + .5f * MathF.Cos(t * 1.9f - u * 12f - weave * 5f);
            glimmer *= glimmer;
            float span = (.018f + .061f * glimmer) * size / star.Width;
            batch.Draw(star, p, null, gold * (light * glimmer * glimmer), 0f, origin,
                new Vector2(span, span * 1.26f), SpriteEffects.None, 0f);
        }

        // Staggered updrafts along the selvages. Fade before wrapping, even during a break.
        for (int i = 0; i < 56; i++)
        {
            float seed = i * .618034f;
            float depth = seed - MathF.Floor(seed);
            float travel = i * .414214f + t * (.025f + .032f * depth);
            float life = travel - MathF.Floor(travel);
            float flutter = MathF.Sin(i * 7.3f + t * (1f + depth));
            float edge = .033f + .092f * depth + .018f * flutter - .05f * weave - .14f * part;
            float y = 1f - life + drop * (.11f + .15f * depth);
            Vector2 p = screen * new Vector2(i % 2 == 0 ? edge : 1f - edge, y);
            float veil = MathHelper.SmoothStep(0f, 1f, Vector2.DistanceSquared(frame.Focus, p) / (size * size * .055f));
            float shine = (.57f + .43f * MathF.Cos(t * 2.3f + i * 1.43f)) * MathF.Sin(life * MathHelper.Pi);
            Color glint = i % 3 == 1 ? new Color(146, 128, 255, 0) : gold;
            float span = (.012f + .025f * depth + .017f * shine) * size / star.Width;
            batch.Draw(star, p, null, glint * (light * shine * veil), flutter * .3f, origin,
                new Vector2(span, span * (1.25f + drop)), SpriteEffects.None, 0f);
        }
    }
}
