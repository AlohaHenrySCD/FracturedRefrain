using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.ShamanGrove;

// Both the offline panorama and the in-game elevation use this pixel grid.
// Coordinates below are in tiles relative to the fire clearing, positive Y upwards.
internal sealed partial class GroveArt : GroveCanvas
{
    internal const int Scale = 6, Half = 480, Top = 156, Depth = 40;
    internal const int Width = Half * Scale * 2, Height = (Top + Depth) * Scale;
    internal const int Panel = Width / 2;
    internal GroveArt(int panel, bool background) : base(Panel, Height, Scale, (1 - panel) * Panel, Top * Scale, 593)
    {
        if (background)
            Forest();
        else
            Village();

        // Bake the generated contour once, independent of what players later excavate.
        for (int i = 0; i < Half; i++)
        {
            int x = Grove.Center + (panel - 1) * Half + i;
            int row = (Top + Grove.Surface(x) - Ground) * Scale;
            for (; row < Height; row++)
                Array.Clear(Pixels, row * Panel + i * Scale, Scale);
        }
    }

    private void Village()
    {
        Marsh();
        Giant(-1);
        Giant(1);
        Bridge();
        // Only a seam in the bark and a small, dull latch betray the passage.
        int hollow = Grove.Door(Grove.Secret).X - Grove.Center;
        Stroke(hollow - 2, 0, hollow - 1, 6, .24, 0x231727);
        Stroke(hollow - 1, 6, hollow + 1, 8, .24, 0x231727);
        Stroke(hollow + 1, 8, hollow + 2, 0, .24, 0x291929);
        Oval(hollow + 1, 3, .35, .35, 0xab8153);
        Hearth();
    }

    private void Forest()
    {
        for (int row = 0; row < Height; row++)
        {
            float t = row / (float)Height;
            Color sky = t < .64f ? Color.Lerp(Ink(0x14172d), Ink(0x47768b), t / .64f) :
                Color.Lerp(Ink(0x47768b), Ink(0x522b68), (t - .64f) / .36f);
            Run(0, row, Panel, sky);
        }
        for (int i = 0; i < 550; i++)
            Oval(J(Half), 122 + J(32), .11, .11, 0x7da2b2);
        for (int layer = 0; layer < 3; layer++)
        {
            int c = layer switch { 0 => 0x37566d, 1 => 0x274658, _ => 0x1b3245 };
            for (int i = -Half; i < Half + 10; i += 5 + layer * 5)
            {
                double x = i + J(4), h = 90 - layer * 16 + J(25) - 23 * Math.Cos(x / 87);
                Snag(x, -15, h + 15, c, false);
                for (int k = 0; k < 30; k++)
                {
                    double u = x + J(11), v = h - 16 + J(18);
                    Oval(u, v, 4 + J(3), 5 + J(3), c);
                    for (int j = 0; j < 9; j++)
                        Oval(u + J(5), v + J(6), 1 + J(.8), 1.6 + J(1), c);
                }
                Oval(x, -4, 22, 21 + J(12), c);
            }
        }
        // Banks of violet mist drift across the silhouettes.
        for (int i = 0; i < 180; i++)
            Halo(J(Half), 14 + J(24), 18 + J(12), 0x9d6ba8, .13);
    }

    private void Snag(double x, double y, double height, int color, bool near)
    {
        double lean = J(.21), last = x;
        for (int i = 1; i <= 7; i++)
        {
            double h = height / 7, next = x + lean * h * i + J(h * .33);
            double top = y + h * i, r = (8 - i) * height / 146;
            Stroke(last, top - h, next, top, r, color, r * .76);
            if (near)
                Stroke(last - r * .56, top - h, next - r * .56, top, r * .17, 0x523649, .14);
            if (i > 1)
            {
                int dir = i % 2 == 0 ? 1 : -1;
                double fork = next + h * dir * (.84 + J(.36)), tip = top + h * (.4 + J(.55));
                Stroke(next, top, fork, tip, r * .69, color, r * .4);
                Stroke(fork, tip, fork + h * dir * .6, tip + h, r * .41, color, .08);
                Stroke(fork, tip, fork + h * dir, tip + h * .14, r * .31, color, .08);
                Stroke(fork, tip, fork + h * dir * .1, tip + h * .74, r * .29, color, .05);
                if (near)
                    for (int j = 0; j < 4; j++)
                        Stroke(fork + j * dir, tip, fork + j * dir + .5, tip - 7 + J(5), .21, 0x342136, .04);
            }
            last = next;
        }
    }

    private void Marsh()
    {
        foreach (int x in new[] { -269, -257, -220, -214, -162, -154, 155, 163, 202, 211, 248, 256 })
        {
            int h = Ground - Grove.Surface(Grove.Center + x);
            Snag(x, h, 43 + J(23), 0x211b31, true);
            for (int i = 0; i < 6; i++)
            {
                double y = h + 3 + J(3);
                Oval(x + J(3), y, 1.6, .5, 0x863651);
            }
        }
        if (HarborSystem.WideShore)
            foreach (int x in new[] { -334, -286, -279, 263, 270, 319, 333 })
                Snag(x, Ground - Grove.Surface(Grove.Center + x), 36 + J(17), 0x211b31, true);
        foreach (var (left, right, _) in Grove.Pools)
        {
            for (int x = left + 3; x <= right - 3; x++)
            {
                int span = (x - left) % 13;
                if (span >= 11)
                    continue;
                int u = x - Grove.Center;
                Box(u, -1.4, 1, .9, 0x4d3036);
                if (span is 3 or 10)
                {
                    int length = Grove.Surface(x) - Ground + 1;
                    Box(u, 1, 1, length, 0x321e31);
                    Box(u, 1, .32, length, 0x945742);
                    Box(u - .2, 1, 1.4, .4, 0xe2985a);
                }
            }
            foreach (int edge in new[] { left, right })
            for (int i = 0; i < 28; i++)
            {
                double x = edge - Grove.Center + J(5), y = Ground - Grove.Surface(Grove.Center + (int)x);
                double a = x + J(2), b = y + 5 + J(4);
                Stroke(x, y, a, b, .28, i % 2 == 0 ? 0x696037 : 0x9c8541, .06);
                if (i % 3 == 0)
                    Stroke(a, b, a + .18, b + 1.2, .33, 0xe59945, .26);
            }
        }
        int pier = Grove.Pier.X - Grove.Center;
        for (int i = pier - 12; i <= pier + 6; i += 6)
        {
            Box(i, 3, 1, 3, 0x482735);
            Box(i, 3, .4, 3, 0xd48d4d);
            if (i != pier + 6)
                Rope(i, i + 6, 2, 1);
        }
        Lamp(pier + 6, 5);
    }
}

// The real street section may have been unloaded by the multiplayer client.
// Reconstruct the soil and the same roots without reading any remote tiles.
internal sealed class GroveSoil : GroveCanvas
{
    internal const int Lip = 6, Height = (GroveArt.Depth + Lip) * GroveArt.Scale;
    internal GroveSoil(int panel) : base(GroveArt.Panel, Height,
        GroveArt.Scale, (1 - panel) * GroveArt.Panel, Lip * GroveArt.Scale, 193)
    {
        for (int x = -GroveArt.Half; x < GroveArt.Half; x++)
        {
            int y = Ground - Grove.Surface(Grove.Center + x);
            Box(x, y, 1, GroveArt.Depth + y, 0x28172c);
            Box(x, y, 1, 9, 0x3c2131);
            Box(x, y, 1, 1, 0x737637);
            for (int k = 0; k < 24; k++)
                Box(x + .5 + J(.5), y - 4.5 + J(4.5), .18, .28, 0x502736);
        }
        foreach (int side in new[] { -1, 1 })
        for (int i = 0; i < 9; i++)
        for (int d = 1; d <= GroveArt.Depth; d++)
        {
            int x = Grove.Root(side, i, d), radius = (58 - d) / 15;
            Box(x - radius, -d, radius * 2 + 1, 1, 0x4e2a37);
            Box(x - radius, -d, 1, 1, 0x7a3f41);
        }
    }
}
