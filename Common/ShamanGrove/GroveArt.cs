using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.ShamanGrove;

// Both the offline panorama and the in-game elevation use this pixel grid.
// Coordinates below are in tiles relative to the fire clearing, positive Y upwards.
internal sealed partial class GroveArt : GroveCanvas
{
    internal const int Scale = 6, Top = 156, Depth = 40;
    internal const int PanelTiles = 320, Panel = PanelTiles * Scale, Height = (Top + Depth) * Scale;
    internal static int Panels => Grove.DeepForest ? 5 : 3;
    internal static int Width => Panel * Panels;
    internal static int Half => PanelTiles * Panels / 2;
    internal static int Origin(int panel) => Half * Scale - panel * Panel;
    internal GroveArt(int panel, bool background) : base(Panel, Height, Scale, Origin(panel), Top * Scale, 593)
    {
        if (background)
            Forest();
        else
            Village();

        // Bake the generated contour once, independent of what players later excavate.
        for (int i = 0; i < PanelTiles; i++)
        {
            int x = Grove.Center - Half + panel * PanelTiles + i;
            int row = (Top + Grove.Surface(x) - Ground) * Scale;
            for (; row < Height; row++)
                Array.Clear(Pixels, row * Panel + i * Scale, Scale);
        }
    }

    private void Village()
    {
        Bridge();
        // Only a seam in the bark and a small, dull latch betray the passage.
        int hollow = Grove.Door(Grove.Secret).X - Grove.Center;
        Stroke(hollow - 2, 0, hollow - 1, 6, .24, 0x231727);
        Stroke(hollow - 1, 6, hollow + 1, 8, .24, 0x231727);
        Stroke(hollow + 1, 8, hollow + 2, 0, .24, 0x291929);
        Oval(hollow + 1, 3, .35, .35, 0xab8153);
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
        // Distant silhouettes sit behind the native walls, never over the bark.
        Marsh();
        foreach (int side in new[] { -1, 1 })
            foreach (var (x, y, r) in Grove.Crowns)
                Crown(x * side, y + J(2), r);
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
        if (Grove.DeepForest)
        {
            // Frame each crossing with a cluster of drowned trunks on the banks.
            foreach (var (left, right, depth) in Grove.Pools)
            foreach (int x in new[] { left - 11, left - 4, right + 5, right + 12 + depth / 2 })
                Snag(x - Grove.Center, Ground - Grove.Surface(x), 37 + depth + J(21), 0x211b31, true);
            return;
        }
        foreach (int x in new[] { -269, -257, -220, -214, -162, -154, 155, 163, 202, 211, 248, 256 })
        {
            int h = Ground - Grove.Surface(Grove.Center + x);
            Snag(x, h, 43 + J(23), 0x211b31, true);
        }
        if (HarborSystem.WideShore)
            foreach (int x in new[] { -334, -286, -279, 263, 270, 319, 333 })
                Snag(x, Ground - Grove.Surface(Grove.Center + x), 36 + J(17), 0x211b31, true);
    }
}

// The real street section may have been unloaded by the multiplayer client.
// Reconstruct the soil and the same roots without reading any remote tiles.
internal sealed class GroveSoil : GroveCanvas
{
    internal const int Lip = 7, Height = (GroveArt.Depth + Lip) * GroveArt.Scale;
    internal GroveSoil(int panel) : base(GroveArt.Panel, Height,
        GroveArt.Scale, GroveArt.Origin(panel), Lip * GroveArt.Scale, 193)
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
