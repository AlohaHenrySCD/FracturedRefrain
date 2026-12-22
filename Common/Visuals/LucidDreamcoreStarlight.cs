using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Visuals;

/// <summary>
/// A small emissive window into the sky behind the two night pillars. Their opaque pixels
/// fit in the left quarter of the approved 1024 x 448 layer. All calculations use 2 x 2 cells.
/// </summary>
internal sealed class LucidDreamcoreStarlight : IDisposable
{
    private const int Width = 128;
    private const int Height = 224;
    private readonly bool[] _mask = new bool[Width * Height];
    private readonly Color[] _pixels = new Color[Width * Height];
    private readonly Vector4[] _stars = new Vector4[610];
    private Texture2D _light;
    private ulong _nextUpdate;
    private int _previousShift;

    private void Initialize(Texture2D arcade)
    {
        // Read the approved silhouette just once, on the render thread. Keep grass and archways dark.
        Color[] source = new Color[4 * Width * Height];
        arcade.GetData(0, new Rectangle(0, 0, 2 * Width, 2 * Height), source, 0, source.Length);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Color c = source[4 * y * Width + 2 * x];
                _mask[y * Width + x] = c.A == 255 && c.G <= c.B && c.B >= c.R + 8;
            }
        }

        uint seed = 1589;
        float Next() => (seed = unchecked(seed * 1664525u + 1013904223u)) / 4294967296f;
        for (int i = 0; i < _stars.Length; i++)
            _stars[i] = new Vector4(Next() * 512, Next() * 288, Next(), Next() * MathHelper.TwoPi);
        _light = new Texture2D(arcade.GraphicsDevice, Width, Height);
    }

    internal void Update(Texture2D arcade, float time, float camera, int archOffset)
    {
        if (_light is null)
            Initialize(arcade);

        // Update the veil at 20 Hz while stationary. Always follow a moving camera.
        float shift = time * 2.65f - camera * 0.039f - archOffset;
        int integerShift = (int)MathF.Floor(shift);
        if (Main.GameUpdateCount < _nextUpdate && integerShift == _previousShift)
            return;
        _nextUpdate = Main.GameUpdateCount + 3;
        _previousShift = integerShift;

        Array.Clear(_pixels);
        for (int x = 0; x < Width; x++)
        {
            float u = (x - shift) * 0.064f;
            int y = (int)MathF.Round(94 + 8 * MathF.Sin(u + time * 0.23f) + 17 * MathF.Cos(0.39f * u - time * 0.18f));
            float light = 0.44f + 0.17f * MathF.Sin(2.2f * u + time * 0.53f) + 0.21f * MathF.Sin(u * 4.7f + time * 0.36f);
            int span = (int)MathF.Round(8 + light * 14);
            for (int d = -span; d <= 2; d++)
            {
                float edge = d <= 0 ? 1f + d / (float)span : 1f - d / 3f;
                Put(x, y + d, new Color(115, 218, 255, 0) * (0.26f * light * edge * edge));
            }
        }

        foreach (Vector4 star in _stars)
        {
            int x = (int)MathF.Floor(star.X + shift) & 511;
            int y = (int)star.Y;
            if (x > Width || y >= Height)
                continue;

            float twinkle = 0.5f + 0.5f * MathF.Sin(star.W + time * (0.7f + star.Z * 0.8f));
            Color color = star.Z < 0.66f ? new Color(193, 217, 255, 0) : new Color(255, 248, 221, 0);
            Put(x, y, color * ((0.28f + 0.72f * twinkle) * (0.48f + 0.5f * star.Z)));
            if (star.Z > 0.91f && twinkle > 0.65f)
            {
                Color ray = color * ((twinkle - 0.65f) * 1.15f);
                Put(x - 1, y, ray);
                Put(x + 1, y, ray);
                Put(x, y - 1, ray);
                Put(x, y + 1, ray);
            }
        }
        _light.SetData(_pixels);
    }

    private void Put(int x, int y, Color value)
    {
        if ((uint)x < Width && (uint)y < Height && _mask[y * Width + x])
            _pixels[y * Width + x] = value;
    }

    internal void Draw(SpriteBatch batch, int left, int width, int height, Color tint) =>
        batch.Draw(_light, new Rectangle(left, 0, width / 4, height), tint);

    public void Dispose() => _light?.Dispose();
}
