using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Visuals;

/// <summary>Monochrome plate exposed by the shutter. The foreground rain on the glass is drawn separately.</summary>
internal sealed class LucidDreamcoreCity : IDisposable
{
    private const int Width = 512;
    private const int Height = 288;
    private Texture2D _distance;
    private Texture2D _rooftops;

    internal void Draw(SpriteBatch batch, float camera, float seconds, float scale)
    {
        if (_distance is null)
        {
            _distance = Develop(batch.GraphicsDevice, near: false);
            _rooftops = Develop(batch.GraphicsDevice, near: true);
        }

        int width = (int)MathF.Round(Width * 2 * scale);
        // Keep the telegraph poles at the margins even during long dashes or a teleport.
        float pan = 400f * MathF.Tanh(camera / 400f) * scale;
        DrawPlate(batch, _distance, width, pan * 0.045f);
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
        {
            int size = (int)(580 * scale);
            int x = (int)(Main.screenWidth * 0.64f + MathF.Sin(seconds * 0.25f) * 28 * scale);
            batch.Draw(bloom, new Rectangle(x - size / 2, -size / 3, size, size), new Color(72, 72, 72, 0));
        }

        DrawPlate(batch, _rooftops, width, pan * 0.14f);
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D rain))
            return;

        Vector2 origin = rain.Size() / 2f;
        for (int i = 0; i < 92; i++)
        {
            float depth = (i % 7) / 6f;
            float y = (i * 137 + seconds * (128 + depth * 160)) % 608 - 16;
            float x = i * 367 - y * 0.15f - camera * (0.1f + depth * 0.06f);
            x -= MathF.Floor(x * scale / Main.screenWidth) * Main.screenWidth / scale;
            Vector2 size = new Vector2(10 + depth * 20, 2 + depth * 2) * scale / rain.Size();
            batch.Draw(rain, new Vector2(x, y) * scale, null, new Color(60, 60, 60, 0) * (0.25f + 0.6f * depth),
                MathHelper.PiOver2 + 0.15f, origin, size, SpriteEffects.None, 0f);
        }
    }

    private static void DrawPlate(SpriteBatch batch, Texture2D texture, int width, float offset)
    {
        int start = ((Main.screenWidth - width) / 2 - (int)offset) % width;
        for (int x = start > 0 ? start - width : start; x < Main.screenWidth; x += width)
            batch.Draw(texture, new Rectangle(x, 0, width, Main.screenHeight), Color.White);
    }

    // Bake the architectural silhouettes once. The fog swallows distant windows first.
    private static Texture2D Develop(GraphicsDevice device, bool near)
    {
        Color[] image = new Color[Width * Height];
        Random random = new(near ? 7129 : 1958);
        void Fill(int x, int y, int w, int h, int value)
        {
            Color ink = new(value, value, value);
            for (int row = Math.Max(0, y); row < Math.Min(Height, y + h); row++)
                Array.Fill(image, ink, row * Width + x, Math.Min(w, Width - x));
        }

        if (!near)
        {
            for (int y = 0; y < Height; y++)
                Fill(0, y, Width, 1, (int)MathHelper.SmoothStep(61, 184, y / 177f));
        }

        int step = near ? 32 : 16;
        for (int x = 0; x < Width; x += step)
        {
            float edge = MathF.Abs((x + step / 2f) * 2 / Width - 1f);
            int roof = (near ? 235 : 188) - random.Next(8, 46) - (int)(edge * edge * (near ? 79 : 62));
            int shade = near ? random.Next(33, 60) : random.Next(95, 133);
            int w = step - random.Next(0, 4);
            Fill(x, roof, w, Height - roof, shade);
            Fill(x, roof + 2, w, 1, shade + 9);
            Fill(x, roof, w / 4, Height - roof, shade - 8);
            if (random.Next(3) != 0)
            {
                Fill(x + 3, roof - 6, w / 2, 6, shade - 4);
                Fill(x + 5, roof - random.Next(9, 25), near ? 2 : 1, 25, shade - 8);
            }

            for (int row = roof + 7; row < Height; row += near ? 8 : 6)
            {
                for (int col = x + 3; col < x + w - 3; col += near ? 6 : 4)
                {
                    int lamp = random.Next(9) == 0 ? random.Next(150, 222) : shade - 11;
                    Fill(col, row, near ? 3 : 1, near ? 4 : 2, lamp);
                }
            }
        }

        if (near)
        {
            // A pair of slack cables enters from each edge and disappears behind the eaves.
            for (int i = 0; i < 2; i++)
            {
                int pole = i == 0 ? 52 : 454;
                Fill(pole, 93, 3, Height, 26);
                Fill(pole - 8, 99, 19, 2, 29);
                for (int x = 0; x < 125; x++)
                {
                    float u = (x - 53f) / 72f;
                    int y = 99 + (int)(u * (u < 0 ? -25f : 92f) + 29 * MathF.Abs(MathF.Sin(u * MathF.PI)));
                    int px = i == 0 ? x : Width - 6 - x;
                    Fill(px, y, 1, 2, 43);
                    Fill(px, y + 7 + (int)(7 * u * u), 1, 2, 49);
                }
            }
        }

        for (int y = 0; y < Height; y++)
        {
            float fog = MathHelper.SmoothStep(0, near ? 0.25f : 0.85f, (y - 108f) / 162f);
            for (int i = y * Width; i < (y + 1) * Width; i++)
            {
                if (image[i].A > 0)
                    image[i] = Color.Lerp(image[i], new Color(162, 162, 162), fog);
            }
        }

        Texture2D result = new(device, Width, Height);
        result.SetData(image);
        return result;
    }

    public void Dispose()
    {
        _distance?.Dispose();
        _rooftops?.Dispose();
    }
}
