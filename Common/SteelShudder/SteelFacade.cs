using System;
using static FracturedRefrain.Common.SteelShudder.SteelScene;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed partial class SteelFacade : SteelCanvas
{
    internal SteelFacade(Image image) : base(image)
    {
        switch (image.Layer)
        {
            case Layer.Sky: Skyline(); break;
            case Layer.Street: Street(); break;
            case Layer.Room: Interior(image.Index); break;
            case Layer.Train: Train(); break;
            case Layer.Bowl: Dessert(); break;
            default: Box(0, 0, 1, 1, 0xffffff); break;
        }
    }

    private void Skyline()
    {
        int horizon = Dusk ? 0xff994b : Dye(0xfffbd9, 0xd26d8e);
        int middle = Dusk ? 0xfa7371 : Dye(0x88e1ff, 0x37468e);
        int zenith = Dusk ? 0x5e51a2 : Dye(0x1885da, 0x0a1033);
        Fade(0, 0, Width, 260, horizon, middle);
        Fade(0, 260, Width, Height - 260, middle, zenith);
        var rng = new Random(4520);
        if (Night)
        {
            var stars = new Random(568);
            for (int i = 0; i < 1250; i++)
            {
                int x = stars.Next(Width), y = stars.Next(175, Height);
                Box(x, y, 1, 1, Mix(0x445b99, 0xecffff, stars.NextDouble()));
                if (i % 37 == 0)
                    Glow(x, y, 6, 0xbbebff, .42f);
            }
        }
        int sun = Dusk ? 245 : 418;
        Glow(1148, sun, 156, Dye(0xfffbd2, 0x8cb5ff), .36f);
        Glow(1148, sun, 61, Dye(0xfffbd2, 0xc8e7ff), .7f);
        Oval(1148, sun, 23, 23, Dye(0xfffee4, 0xeeffff));
        int[] clouds = Dusk ? [0xffce88, 0xe96679, 0xbd5880] :
            Night ? [0x344680, 0x2b3970, 0x283561] : [0xfffef4, 0xe5faff, 0xc0ecff];
        for (int cloud = 0; cloud < 44; cloud++)
        {
            int cx = rng.Next(Width), cy = rng.Next(186, 477);
            int r = rng.Next(38, 119);
            for (int layer = 0; layer < 3; layer++)
            for (int i = 0; i < 18; i++)
            {
                int dx = rng.Next(-r, r), h = (int)((1 - Math.Abs(dx) / (float)r) * r * .36f);
                int ry = rng.Next(1, 6 + h), rx = rng.Next(17, 46);
                for (int wrap = -1; wrap <= 1; wrap++)
                    Oval(cx + dx + wrap * Width, cy - layer * 5 + ry / 2, rx, Math.Max(1, ry / (1 + layer)), clouds[layer]);
            }
        }
        for (int i = 0; i < 14; i++)
        {
            int x = 230 + rng.Next(-72, 98), y = 385 + rng.Next(-36, 29);
            Line(x - 4, y + 2, x, y, Dye(0x568eb9, 0x8fa4d1));
            Line(x, y, x + 5, y + 3, Dye(0x568eb9, 0x8fa4d1));
        }
        var windows = new Random(920);
        for (int layer = 0; layer < 3; layer++)
        {
            int fog = Dusk ? 0xfa8681 : Dye(0xbbeeff, 0x5b5197);
            int shade = Mix(fog, Dye(0x2270a2, 0x0b1841), .25 + .28 * layer);
            for (int x = 0; x < Width;)
            {
                int w = rng.Next(12, 37) + layer * 5;
                int h = rng.Next(80, 235) - 23 * layer;
                if (rng.Next(8) == 0)
                    h += rng.Next(50, 121);
                int wall = Mix(shade, fog, rng.NextDouble() * .28);
                Box(x + 3, h, w / 2, 5, shade);
                Box(x + 5, h, 1, 14, shade);
                Fade(x, 0, w, h, Mix(wall, fog, .5), wall);
                Box(x, 0, w / 4, h, shade);
                Box(x + w - 2, 0, 2, h, Mix(wall, fog, .65));
                for (int j = 5; j < h - 5; j += layer + 4)
                {
                    if (!Night)
                        Box(x + w / 4, j, 3 * w / 4, 1, Mix(wall, fog, .47));
                    else
                        for (int i = 2; i < w - 2; i += 4)
                            if (windows.Next(4) == 0)
                                Box(x + i, j, 2, 2, windows.Next(2) == 0 ? 0xfbd592 : 0x73bced);
                }
                if (Night)
                    Box(x, h, w, 1, windows.Next(2) == 0 ? 0xf17dbb : 0x46ddfd);
                x += w + rng.Next(1, 8);
            }
        }
    }

    private void Street()
    {
        // Towers recede in staggered planes. The two inclined edges frame the financial district.
        Tower(1646, 236, 401, 1);
        Tower(1739, 226, 382, 0);
        Tower(1793, 272, 536, 1);
        Tower(1874, 302, 682, 2);
        Tower(1906, 224, 498, 1);
        Tower(2015, 296, 732, 1);
        Tower(2051, 175, 501, 0);
        Tower(1958, 394, 993, 2);
        for (int x = 1588; x < 1660; x += 23)
            Apartments(x, 174, 298 + (x * 47 % 203));
        for (int x = 1812; x <= 1880; x += 34)
            Apartments(x, 256, 205 + (x * 31 % 121));
        LoadingBay(1846 * 8);
        Plaza(1958 * 8);
        Shop(27, "WOK  88", 0xdf4438);
        Shop(26, "SWEET  SOUP", 0xe46136);
        Shop(25, "METRO  4", 0x009781);
        Shop(24, "HUAQIANG", 0x1163b0);
        Shop(23, "ARMORY", 0x475e59);
        Atrium(2092, 461, 258, "ARRIVALS");
        Atrium(2026, 427, 267, "BAY  MALL");
        Bridge();
        Rail();
        Entrance(22, "FUTIAN  TOWER", 0x137fa4);
        foreach (int x in new[] { 1579, 1592, 1641, 1656, 1709, 1779, 1843, 1908, 1929, 1993, 2050, 2063, 2117, 2133 })
            Palm(x * 8, 0, 102 + x % 64);
        Bus(1718 * 8, 0);
        Bus(2110 * 8, 0);
        Kiosk(1598 * 8, 0);
        Sign(1591, 155, "炒河粉", 0x9b282e);
        Sign(1664, 32, "糖水", 0xab2c22);
        Sign(1790, 97, "电子", 0x0b6387);
        Sign(2057, 101, "福田", 0x255887);
        Kiosk(1631 * 8, 0);
        for (int i = 0; i < 4; i++)
            Garland((1582 + 18 * i) * 8, 144, 150 + i % 2 * 13);
        for (int x = 1586; x < 2136; x += 26)
        {
            if (Math.Abs(x - 1614) < 6 || Math.Abs(x - 2092) < 6)
                continue;
            Lamp(x * 8, 0);
        }
        for (int x = 2056; x < 2158; x += 10)
            if (Math.Abs(x - 2092) > 5 && Math.Abs(x - 2150) > 5)
                Planter(x * 8, 0, 44);
        for (int x = 1836; x <= 1856; x += 5)
        {
            Box(x * 8, 0, 24, 12, 0x263851);
            for (int i = 1; i < 19; i += 7)
                Line(x * 8 + i, 2, x * 8 + i + 4, 9, 0xffbc46, 3);
        }
        for (int x = 2136 * 8; x < 2159 * 8; x += 24)
            Box(x, 0, 3, 12, Dye(0x406987, 0x6284a8));
        Box(2136 * 8, 11, 23 * 8, 2, Dye(0xd3f8ff, 0x75c6fc));
    }

    private void Tower(int center, int w, int h, int shape)
    {
        int x = center * 8 - w / 2;
        if (!Visible(x, w))
            return;
        var rng = new Random(center);
        int metal = Dye(0xe6fcff, 0x3d6493), frame = Dye(0x47789c, 0x112449);
        int glow = shape == 2 ? 0x69faff : 0x9aa3ff;
        for (int y = 0; y < h; y++)
        {
            double t = (double)y / h;
            int inset = shape == 2 ? (int)(w * (.08 * t + .31 * Math.Pow(t, 14))) :
                shape == 1 ? Math.Max(0, (y - h + 85) / 2) : 0;
            int l = x + inset, r = x + w - inset, spine = l + (r - l) / 4;
            int glass = Mix(Dye(0xbdefff, 0x324d7d), Dye(0x228bca, 0x112048), t);
            Box(l, y, spine - l, 1, Mix(glass, frame, .7));
            Box(spine, y, r - spine, 1, glass);
            int band = (y * 3 / 5 + center) % 360;
            for (int j = -1; j <= 1; j++)
            {
                int u = spine + band + j * 360;
                int start = Math.Max(spine, u);
                Box(start, y, Math.Min(r, u + 97) - start, 1, Mix(glass, metal, .37));
                Box(Math.Max(spine, u + 110), y, Math.Min(r, u + 120) - Math.Max(spine, u + 110), 1, metal);
            }
            if (y % 22 < 3)
                Box(l, y, r - l, 1, y % 22 == 0 ? metal : frame);
            if (y % 22 == 18 && Night)
                for (int u = l + 6; u < r - 15; u += 16)
                    if (rng.Next(9) == 0)
                        Fade(u, y - 13, 12, 13, 0x627596, rng.Next(2) == 0 ? 0xffe6ad : 0xb7edff);
            for (int i = 1; i < 24; i++)
                Box(l + (r - l) * i / 24, y, i % 4 == 0 ? 3 : 1, 1, i % 4 == 0 ? metal : frame);
            Box(l, y, 4, 1, Night ? glow : metal);
            Box(spine, y, 4, 1, Night ? glow : metal);
            Box(r - 4, y, 4, 1, metal);
        }
        if (shape == 2)
        {
            Line(center * 8, h, center * 8, h + 32, metal, 2);
            Oval(center * 8, h + 32, 2, 2, 0xff4d55);
            Glow(center * 8, h + 32, 14, 0xff494c, .48f);
        }
    }
}
