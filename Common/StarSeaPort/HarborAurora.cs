using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.StarSeaPort;

internal static class HarborAurora
{
    private static int Period => StarTideBackdrop.Period;
    private const float Tau = MathHelper.TwoPi;

    // The current moves the camera by one period. Keep both colour and brightness
    // continuous across it, including the light sampled by the street facades.
    internal static Color Light(float worldX, float time)
    {
        float phase = worldX % Period * (Tau / Period);
        float hue = MathF.Sin(2 * phase + Tau * time / 72 + 0.3f * MathF.Sin(phase - Tau * time / 90));
        Color blue = new(119, 212, 255);
        return hue > 0 ? Color.Lerp(blue, new Color(106, 255, 202), hue)
            : Color.Lerp(blue, new Color(218, 174, 255), -hue);
    }

    private static Color Radiance(float worldX, float time)
    {
        float phase = worldX % Period * (Tau / Period);
        Color light = Light(worldX, time);
        light.A = 0;
        return light * (0.64f + 0.25f * MathF.Sin(3 * phase - Tau * time / 45)
            + 0.11f * MathF.Cos(7 * phase + Tau * time / 30));
    }

    internal static void DrawCurtains(SpriteBatch batch, Rectangle view, int top, int sky, float turn, float time)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D ray))
            return;

        // The streak's bright head follows the lower hem. Overlap the soft tails
        // in one batch so the two folds stay continuous at any zoom.
        Vector2 head = new(ray.Width * 0.86f, ray.Height * 0.5f);
        int step = Math.Max(4, (view.Width + 191) / 192);
        int pad = sky / 8 + step * 4;
        for (int x = view.Left - pad; x < view.Right + pad; x += step)
        {
            Color glow = Radiance(Main.screenPosition.X + x, time);
            float offset = (x - view.Center.X) / (float)view.Width;
            for (int layer = 0; layer < 2; layer++)
            {
                float phase = layer == 0 ? Tau * (turn + offset * 1.36f + time / 90)
                    : Tau * (turn * 2 + offset * 1.92f - time / 120);
                float fold = phase + 0.42f * MathF.Sin(phase * 2 - Tau * time / 48);
                float bow = MathF.Sin(fold) + 0.3f * MathF.Sin(fold * 3 + Tau * time / 40);
                float fringe = MathF.Sin(fold * 24 + Tau * time / 12);
                float y = top + sky * (0.32f + layer * 0.17f + 0.12f * bow);
                float length = sky * (0.52f + 0.11f * MathF.Cos(fold * 4) + 0.06f * fringe);
                float tilt = 0.09f + 0.055f * MathF.Sin(phase);
                float alpha = (layer == 0 ? 0.11f : 0.21f) * (1 + 0.26f * fringe);
                batch.Draw(ray, new Vector2(x, y), null, glow * alpha, MathHelper.PiOver2 + tilt, head,
                    new Vector2(length / ray.Width, step * 7f / ray.Height), SpriteEffects.None, 0);
            }
        }
    }

    internal static void DrawReflections(SpriteBatch batch, Rectangle view, int horizon, int water, float time)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            return;

        // Anchor each pool of reflected light to the same world column as its curtain.
        const int stride = 64;
        int camera = (int)MathF.Round(Main.screenPosition.X);
        int first = (view.Left + camera) / stride * stride - stride * 2;
        Rectangle center = new(0, bloom.Height / 4, bloom.Width, bloom.Height / 2);
        for (int column = first; column < view.Right + camera + stride * 2; column += stride)
        {
            Color glow = Radiance(column, time);
            int x = column - camera;
            batch.Draw(bloom, new Rectangle(x - 128, horizon, 256, water), center, glow * 0.16f);
            ulong seed = Utils.RandomNextSeed((ulong)(column % Period));
            for (int i = 0; i < 3; i++)
            {
                float depth = Utils.RandomFloat(ref seed);
                float wave = MathF.Sin(Tau * (Utils.RandomFloat(ref seed) + time / (3 + i)));
                int cx = x + (int)(32 * wave);
                int y = horizon + (int)(water * (0.08f + depth * 0.86f));
                int half = (int)((26 + depth * 42) * (1 + wave * 0.36f));
                batch.Draw(bloom, new Rectangle(cx - half, y - 3, half * 2, 6), glow * (0.3f + wave * 0.21f));
            }
        }
    }

    internal static void DrawMotes(SpriteBatch batch, float time)
    {
        if (!StarTideSystem.Outdoors || !ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            return;

        // One drifting mote per world cell. Seed only visible cells and their
        // neighbours so panning, zooming and crossing a current never reshuffle them.
        const int cell = 128;
        Rectangle view = StarTideBackdrop.VisibleArea();
        view.Offset((int)Main.screenPosition.X, (int)Main.screenPosition.Y);
        if (view.Top >= StarTide.Surface)
            return;
        view.Inflate(28, 28);
        int bottom = Math.Min(view.Bottom, StarTide.Surface);
        for (int col = view.Left / cell - 1; col <= view.Right / cell + 1; col++)
        for (int row = view.Top / cell - 1; row <= bottom / cell + 1; row++)
        {
            ulong seed = Utils.RandomNextSeed((ulong)(row * (Period / cell) + col % (Period / cell)));
            float dx = Utils.RandomFloat(ref seed) * cell;
            float y = (row + Utils.RandomFloat(ref seed)) * cell;
            float age = (Utils.RandomFloat(ref seed) + time / 16) % 1;
            float size = Utils.RandomFloat(ref seed);
            dx += 18 * MathF.Sin(Tau * (time / 18 + y / 512)) + 9 * MathF.Sin(Tau * age);
            int x = col * cell + (int)MathF.Round(dx);
            y += (0.5f - age) * (64 + 48 * size);
            int tileX = x / 16, tileY = (int)y / 16;
            if (y >= StarTide.Surface || !view.Contains(x, (int)y)
                || !WorldGen.InWorld(tileX, tileY) || WorldGen.SolidOrSlopedTile(tileX, tileY))
                continue;

            Color color = size > 0.84f ? new Color(255, 221, 161) : Light(x, time);
            color.A = 0;
            float pulse = MathF.Sin(age * MathHelper.Pi) * (0.56f + 0.4f * size);
            color *= pulse * Math.Min(1, (StarTide.Surface - y) / 32);
            int sx = (int)(x - Main.screenPosition.X), sy = (int)(y - Main.screenPosition.Y);
            int r = (int)(5 + 6 * size);
            batch.Draw(bloom, new Rectangle(sx - r, sy - r, r * 2, r * 2), color);
            if (size > 0.65f)
                batch.Draw(bloom, new Rectangle(sx - 28, sy - 28, 56, 56), color * 0.17f);
        }
    }
}
