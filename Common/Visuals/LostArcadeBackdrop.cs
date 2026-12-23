using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// The seven planes share a 1896 x 830 artboard. Positions below are in its texels.
// Keep tML's background batch and transform; only immutable content assets are shared.
internal sealed class LostArcadeBackdrop
{
    private const float Width = 1896, Height = 830;
    private static Asset<Texture2D> Layer(string name) =>
        ModContent.Request<Texture2D>("FracturedRefrain/Assets/Backgrounds/LostArcade/" + name, AssetRequestMode.ImmediateLoad);

    private readonly Asset<Texture2D> horizon = Layer("Horizon");
    private readonly Asset<Texture2D> clouds = Layer("Clouds");
    private readonly Asset<Texture2D> ivory = Layer("Ivory");
    private readonly Asset<Texture2D> arcade = Layer("Arcade");
    private readonly Asset<Texture2D> ribbons = Layer("Ribbons");
    private readonly Asset<Texture2D> meadow = Layer("Meadow");
    private readonly Asset<Texture2D> lilies = Layer("Lilies");
    private readonly Asset<Texture2D> petal = Layer("Petal");

    internal static float Pulse(float seconds) => 0.5f + 0.5f * MathF.Sin(seconds * MathHelper.TwoPi / 7f);

    public void Draw(SpriteBatch batch, float opacity, float seconds, float cameraOffset, float altitude)
    {
        int w = Main.screenWidth, h = Main.screenHeight;
        float sx = w / Width, sy = h / Height;
        float camera = cameraOffset / sx;
        float pulse = Pulse(seconds);
        // Zero at both twilights; day/night changes the paint, never the world's lighting.
        float cycle = (float)Math.Sin(Math.PI * Main.time / (Main.dayTime ? Main.dayLength : Main.nightLength));
        Color paint = Color.Lerp(Color.White, new Color(164, 150, 202), Main.dayTime ? 0 : cycle);
        Color tint = paint * opacity;

        // Leave the disc circular even on 4:3 and ultrawide displays. Only fit the
        // empty sky on either side of it to the available width.
        float unit = Math.Min(sy, w / 1024f);
        int left = (int)MathF.Round(w * 0.5f - 308 * unit - cameraOffset * 0.014f);
        int right = left + (int)MathF.Round(616 * unit);
        Texture2D sky = horizon.Value;
        batch.Draw(sky, new Rectangle(0, 0, left, h), new Rectangle(0, 0, 628, 830), tint);
        batch.Draw(sky, new Rectangle(left, 0, right - left, h), new Rectangle(628, 0, 616, 830), tint);
        batch.Draw(sky, new Rectangle(right, 0, w - right, h), new Rectangle(1244, 0, 652, 830), tint);
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D glow))
        {
            Vector2 sun = new((left + right) * 0.5f, 673 * sy);
            float strength = 0.12f + pulse * 0.14f + (Main.dayTime ? cycle * 0.08f : 0f);
            batch.Draw(glow, sun, null, new Color(255, 88, 40, 0) * (opacity * strength),
                0, glow.Size() * 0.5f, (860 + pulse * 38) * unit / glow.Width, SpriteEffects.None, 0);
        }

        // The cloud banks drift independently. Their outer edges always bleed past the viewport.
        float wind = MathF.Sin(seconds * 0.16f);
        int middle = w / 2;
        int west = (int)MathF.Round((wind * 8 - camera * 0.032f - 14) * sx);
        int east = (int)MathF.Round((MathF.Sin(seconds * 0.23f) * 10 - camera * 0.04f + 17) * sx);
        int cloudY = (int)MathF.Round(altitude * 9 * sy);
        int cloudH = (int)MathF.Round(456 * sy);
        batch.Draw(clouds.Value, new Rectangle(west, cloudY, middle, cloudH), new Rectangle(0, 0, 948, 456), tint);
        batch.Draw(clouds.Value, new Rectangle(middle + east, cloudY, w - middle, cloudH), new Rectangle(948, 0, 948, 456), tint);

        // Both arcades stand on the hills. The stairs and white door move together.
        Vector2 scale = new(sx, sy);
        Vector2 pillar = new(MathF.Round((-16 - camera * 0.10f) * sx), MathF.Round(13 * altitude * sy));
        Vector2 door = new(MathF.Round((1256 - camera * 0.078f) * sx), MathF.Round((370 + 13 * altitude) * sy));
        batch.Draw(ivory.Value, door, null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        batch.Draw(arcade.Value, pillar, null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        DrawTies(batch, pillar, scale, tint, seconds);
        DrawStars(batch, pillar, scale, seconds, opacity);

        // A small overscan gives both fields room to shift without tiling the flowers.
        int hillTop = (int)MathF.Round((552 + altitude * 14) * sy);
        int flowerTop = (int)MathF.Round((640 + altitude * 20) * sy);
        int pad = (int)Math.Ceiling(0.016f * w);
        batch.Draw(meadow.Value, new Rectangle(-pad - (int)(cameraOffset * 0.16f), hillTop,
            w + 2 * pad, h - hillTop), tint);
        batch.Draw(lilies.Value, new Rectangle(-2 * pad - (int)(cameraOffset * 0.33f), flowerTop,
            w + 4 * pad, h - flowerTop), tint);
        DrawPetals(batch, seconds, opacity, cameraOffset, unit);
    }

    private void DrawTies(SpriteBatch batch, Vector2 pillar, Vector2 scale, Color tint, float time)
    {
        // Both silk tails occupy one crop. Where their X ranges overlap, split
        // the strips through the transparent gap between them. Keep each knot fixed.
        Texture2D cloth = ribbons.Value;
        const int step = 6;
        for (int x = 0; x < cloth.Width; x += step)
        {
            int a = (int)MathF.Round((176 + x) * scale.X);
            int b = (int)MathF.Round((176 + x + step) * scale.X);
            if (b <= a)
                continue;
            if (x < 204)
                Strip(0, x < 156 ? 0 : 96, cloth.Height);
            if (x >= 156)
                Strip(156, 0, x < 204 ? 96 : cloth.Height);

            void Strip(int start, int top, int end)
            {
                float u = (x - start) / (start == 0 ? 204f : 276f);
                float phase = time * 2.3f - u * 6f + start * 0.009f;
                float wave = u * u * (8 * MathF.Sin(phase) + 3 * MathF.Sin(phase * 1.7f));
                int y = (int)MathF.Round((296 + top + wave) * scale.Y);
                int height = (int)MathF.Round((296 + end + wave) * scale.Y) - y;
                batch.Draw(cloth, new Rectangle((int)pillar.X + a, (int)pillar.Y + y, b - a, height),
                    new Rectangle(x, top, step, end - top), tint);
            }
        }
    }

    private static void DrawStars(SpriteBatch batch, Vector2 origin, Vector2 scale, float time, float opacity)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            return;
        ReadOnlySpan<Vector2> points = [new(58, 131), new(144, 73), new(219, 194), new(202, 462),
            new(41, 531), new(331, 184), new(364, 557), new(97, 68), new(227, 354)];
        for (int i = 0; i < points.Length; i++)
        {
            float spark = Math.Max(0, MathF.Cos(time * (1.1f + i * 0.09f) + 2.4f * i));
            batch.Draw(flare, origin + points[i] * scale, null, new Color(255, 172, 166, 0) * (spark * spark * opacity),
                0, flare.Size() * 0.5f, (14 + spark * 26) * scale.Y / flare.Width, SpriteEffects.None, 0);
        }
    }

    private void DrawPetals(SpriteBatch batch, float time, float opacity, float offset, float unit)
    {
        Texture2D leaf = petal.Value;
        for (int i = 0; i < 32; i++)
        {
            float age = (time * (0.055f + i % 5 * 0.007f) + i * 0.618034f) % 1;
            float depth = 0.35f + i % 3 * 0.2f;
            float phase = i * 1.71f + time * (1.4f + depth);
            float x = ((i * 0.381966f + age * 0.18f) % 1.2f - 0.1f) * Main.screenWidth
                + MathF.Sin(phase) * 14 * unit - offset * depth;
            float y = (0.98f - age * (0.18f + depth * 0.52f)) * Main.screenHeight + MathF.Cos(phase) * 12 * unit;
            float alpha = MathF.Sin(MathHelper.Pi * age) * opacity;
            Vector2 size = new Vector2(0.18f + 0.82f * MathF.Abs(MathF.Cos(phase)), 1f) * (unit * depth);
            batch.Draw(leaf, new Vector2(x, y), null, Color.White * alpha, phase * 0.8f, leaf.Size() * 0.5f,
                size, SpriteEffects.None, 0);
        }
    }
}
