using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.ShamanGrove;

// Shared deterministic rasterizer. Coordinates are tiles, positive Y upwards.
internal abstract class GroveCanvas(int width, int height, int scale, int originX, int originY, int seed)
{
    internal readonly Color[] Pixels = new Color[width * height];
    protected readonly Random rng = new(seed);
    protected int X(double x) => (int)Math.Round(originX + x * scale);
    protected int Y(double y) => (int)Math.Round(originY - y * scale);
    protected static Color Ink(int rgb) => new(rgb >> 16, rgb >> 8 & 255, rgb & 255);
    protected double J(double amount) => (rng.NextDouble() * 2 - 1) * amount;

    protected void Run(int x, int y, int length, Color color)
    {
        if ((uint)y >= height || x >= width || x + length <= 0)
            return;
        int left = Math.Max(0, x);
        Array.Fill(Pixels, color, y * width + left, Math.Min(width, x + length) - left);
    }

    protected void Box(double x, double y, double w, double h, int color)
    {
        int u = X(x), v = Y(y), end = Math.Max(v + 1, Y(y - h));
        for (; v < end; v++)
            Run(u, v, Math.Max(1, X(x + w) - u), Ink(color));
    }

    protected void Oval(double x, double y, double rx, double ry, int color)
    {
        int u = X(x), v = Y(y), r = (int)(ry * scale);
        // Keep the random sequence identical across panels, skipping only raster work.
        if (u + rx * scale < 0 || u - rx * scale >= width)
            return;
        for (int j = -r; j <= r; j++)
        {
            int w = (int)(rx * scale * Math.Sqrt(1 - (double)(j * j) / Math.Max(1, r * r)));
            Run(u - w, v + j, w * 2 + 1, Ink(color));
        }
    }

    protected void Stroke(double x, double y, double a, double b, double r, int color, double end = -1)
    {
        if (end < 0)
            end = r;
        double margin = Math.Max(r, end);
        if (X(Math.Max(x, a) + margin) < 0 || X(Math.Min(x, a) - margin) >= width)
            return;
        int n = 1 + (int)(Math.Max(Math.Abs(a - x), Math.Abs(b - y)) * scale);
        for (int i = 0; i <= n; i++)
        {
            double t = i / (double)n, radius = r + (end - r) * t;
            Oval(x + t * (a - x), y + t * (b - y), radius, radius, color);
        }
    }

    protected void Halo(double x, double y, double radius, int color, double power)
    {
        int u = X(x), v = Y(y), r = (int)(radius * scale);
        for (int j = Math.Max(-v, -r); j <= r && v + j < height; j++)
        for (int i = Math.Max(-u, -r); i <= r && u + i < width; i++)
        {
            double falloff = 1 - (i * i + j * j) / (double)(r * r);
            if (falloff <= 0)
                continue;
            ref Color p = ref Pixels[(v + j) * width + u + i];
            p = Color.Lerp(p, Ink(color), (float)(power * falloff * falloff));
        }
    }
}
