using System;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.SteelShudder.SteelScene;

namespace FracturedRefrain.Common.SteelShudder;

// Orthographic elevations. Y grows upward from the pavement. Keep seeds in world
// coordinates so leaves, laundry, reflections and windows agree at every block seam.
internal abstract class SteelCanvas
{
    internal readonly Color[] Pixels;
    protected readonly int Left, Right, Width, Height;
    protected readonly bool Night, Dusk;
    protected SteelCanvas(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new Color[Width * Height];
        Right = width;
    }

    protected SteelCanvas(Image image) : this(image.Width, image.Height)
    {
        Left = image.Layer == Layer.Street ? image.Index * Scale : 0;
        Right = Left + Width;
        Night = image.Phase == Phase.Night;
        Dusk = image.Phase == Phase.Dusk;
    }

    protected bool Visible(int x, int width) => x < Right && x + width > Left;
    protected int Dye(int day, int night) => Night ? night : day;
    protected static Color Ink(int c) => new(c >> 16, c >> 8 & 255, c & 255);
    protected static int Mix(int a, int b, double amount)
    {
        Color c = Color.Lerp(Ink(a), Ink(b), (float)Math.Clamp(amount, 0, 1));
        return c.R << 16 | c.G << 8 | c.B;
    }

    protected void Box(int x, int y, int w, int h, int color)
    {
        int l = Math.Max(x, Left), r = Math.Min(x + w, Right);
        if (r <= l || y + h <= 0 || y >= Height)
            return;
        Color ink = Ink(color);
        for (int j = Math.Max(0, y); j < Math.Min(Height, y + h); j++)
            Array.Fill(Pixels, ink, (Height - 1 - j) * Width + l - Left, r - l);
    }

    protected void Fade(int x, int y, int w, int h, int low, int high)
    {
        if (Visible(x, w))
            for (int i = 0; i < h; i++)
                Box(x, y + i, w, 1, Mix(low, high, (double)i / h));
    }

    protected void Line(int x, int y, int u, int v, int color, int size = 1)
    {
        int n = Math.Max(1, Math.Max(Math.Abs(u - x), Math.Abs(v - y)));
        for (int i = 0; i <= n; i++)
            Box(x + (u - x) * i / n, y + (v - y) * i / n, size, size, color);
    }

    protected void Oval(int x, int y, int rx, int ry, int color)
    {
        if (!Visible(x - rx, 2 * rx + 1))
            return;
        for (int j = -ry; j <= ry; j++)
        {
            int r = (int)(rx * Math.Sqrt(1 - (double)j * j / Math.Max(1, ry * ry)));
            Box(x - r, y + j, 2 * r + 1, 1, color);
        }
    }

    protected void Glow(int x, int y, int r, int color, float power)
    {
        Color light = Ink(color);
        for (int j = Math.Max(0, y - r); j < Math.Min(Height, y + r); j++)
        for (int i = Math.Max(Left, x - r); i < Math.Min(Right, x + r); i++)
        {
            float t = 1 - ((i - x) * (i - x) + (j - y) * (j - y)) / (float)(r * r);
            if (t <= 0)
                continue;
            ref Color p = ref Pixels[(Height - 1 - j) * Width + i - Left];
            p = Color.Lerp(p, light, t * t * power);
        }
    }

    // Five-column illuminated channel letters, including the metro line numbers.
    private static readonly string[] Letters =
    [
        "7E0909097E", "7F49494936", "3E41414122", "7F4141221C", "7F49494941", "7F09090901",
        "3E4149497A", "7F0808087F", "00417F4100", "2040413F01", "7F08142241", "7F40404040",
        "7F020C027F", "7F0408107F", "3E4141413E", "7F09090906", "3E4151215E", "7F09192946",
        "2649494932", "01017F0101", "3F4040403F", "1F2040201F", "7F2018207F", "6314081463",
        "0304780403", "6151494543", "3E4549513E", "00427F4000", "4261514946", "2141454B31",
        "1814127F10", "2745454539", "3C4A494930", "0171090503", "3649494936", "064949291E"
    ];

    protected void Text(int center, int y, string text, int s, int color)
    {
        int x = center - (text.Length * 6 - 1) * s / 2;
        foreach (char c in text)
        {
            int k = c is >= 'A' and <= 'Z' ? c - 'A' : c is >= '0' and <= '9' ? 26 + c - '0' : -1;
            if (k >= 0)
                for (int i = 0; i < 5; i++)
                {
                    int bits = byte.Parse(Letters[k].AsSpan(i * 2, 2), System.Globalization.NumberStyles.HexNumber);
                    for (int j = 0; j < 7; j++)
                        if ((bits & (1 << j)) != 0)
                            Box(x + i * s, y + (6 - j) * s, s, s, color);
                }
            x += 6 * s;
        }
    }
}
