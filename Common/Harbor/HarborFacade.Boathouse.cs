using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    internal static HarborFacade Boathouse()
    {
        HarborFacade art = new(896, 552);
        art.Shipwrights();
        return art;
    }

    private void Shipwrights()
    {
        Color pitch = new(25, 33, 54), sea = new(42, 80, 97), oak = new(106, 59, 53);
        Color cut = new(240, 161, 85), timber = new(159, 83, 48), gleam = new(255, 210, 127);
        Color blue = new(38, 89, 137), patina = new(63, 149, 152);

        void Spar(int a, int b, int c, int d, int w)
        {
            int s = w / 2;
            Line(a - s, b - s, c - s, d - s, pitch, w + 2);
            Line(a - s + 1, b - s + 1, c - s + 1, d - s + 1, oak, w - 1);
            Line(a - s + 1, b - s + 1, c - s + 1, d - s + 1, timber, Math.Max(1, w / 3));
            Line(a - s + 1, b - s + 1, c - s + 1, d - s + 1, Gold);
        }

        void Rivet(int x, int y)
        {
            Disc(x, y, 3, pitch);
            Disc(x, y, 2, Iron);
            Rect(x - 1, y - 1, 2, 1, Lime);
        }

        void Wheel(int x, int y, int r)
        {
            Disc(x, y, r + 2, pitch);
            Disc(x, y, r, Gold);
            Disc(x, y, r - 2, Brass);
            Disc(x, y, r - 4, Deep);
            for (int i = 0; i < 8; i++)
            {
                double t = i * Math.PI / 4;
                Line(x, y, x + (int)((r - 2) * Math.Cos(t)), y + (int)((r - 2) * Math.Sin(t)), Brass, 2);
            }
            Rivet(x, y);
        }

        // Rear wall, salt-fogged fanlights, and a high gallery.
        for (int x = 17; x < 879; x++)
        {
            int rise = 33 + Math.Abs(x - 448) * 3 / 10;
            Rect(x, rise, 1, 534 - rise, pitch);
        }
        for (int y = 162; y < 532; y++)
        {
            Color wall = Color.Lerp(pitch, sea, Math.Clamp(1 - Math.Abs(303 - y) / 181f, 0, 1));
            Rect(35, y, 826, 1, wall);
            if (y % 13 == 0)
            {
                Rect(35, y, 826, 1, Color.Lerp(wall, pitch, .42f));
                for (int x = 40 + y % 26; x < 860; x += 31)
                    Rect(x, y, 1, 13, Color.Lerp(wall, pitch, .33f));
            }
            for (int j = 0; j < 11; j++)
                Rect(rng.Next(44, 844), y, rng.Next(1, 7), 1, Color.Lerp(wall, Iron, .12f));
        }
        foreach (int x in new[] { 128, 256, 384, 512, 640, 768 })
        {
            Arch(x, 369, 42, 161, new Color(72, 100, 110));
            Arch(x, 369, 38, 157, pitch);
            Arch(x, 363, 34, 147, patina);
            for (int j = 0; j < 114; j++)
                Rect(x - 34, 250 + j, 69, 1, Color.Lerp(patina, sea, j / 113f));
            for (int j = -3; j <= 3; j++)
                Line(x, 250, x + (int)(35 * Math.Sin(j * .41)), 250 - (int)(35 * Math.Cos(j * .41)), pitch, 2);
            for (int j = -2; j <= 2; j++)
                Rect(x + j * 12, 250, 2, 114, pitch);
            for (int j = 249; j < 369; j += 27)
                Rect(x - 36, j, 73, 3, pitch);
            Rect(x - 44, 367, 89, 5, Iron);
            Rect(x - 44, 371, 89, 4, pitch);
            Rect(x - 70, 170, 13, 360, pitch);
            Rect(x - 68, 181, 3, 340, sea);
        }
        Rect(50, 398, 796, 11, pitch);
        for (int x = 65; x < 840; x += 27)
            Rect(x, 377, 3, 24, pitch);
        Rect(55, 377, 786, 3, pitch);
        Rect(55, 376, 786, 1, Iron);
        for (int x = 130; x < 815; x += 128)
        {
            Rect(x - 36, 428, 72, 68, pitch);
            for (int y = 437; y < 491; y += 15)
            {
                Rect(x - 31, y, 62, 4, sea);
                for (int j = 0; j < 7; j++)
                {
                    int h = rng.Next(3, 11);
                    Rect(x - 30 + j * 9, y - h, 7, h, j % 2 == 0 ? Shade : oak);
                }
            }
        }

        // Long clerestory following the two slopes of the gable.
        for (int x = 136; x < 760; x++)
        {
            int y = 66 + Math.Abs(x - 448) * 3 / 10;
            Rect(x, y, 1, 162 - y, x % 19 < 3 ? pitch : Color.Lerp(Cyan, patina, (x % 19) / 24f));
        }
        Rect(136, 139, 624, 3, pitch);
        Rect(240, 107, 416, 3, pitch);
        for (int x = 80; x < 880; x += 92)
        {
            int y = 46 + Math.Abs(x - 448) * 3 / 10;
            Spar(x, y, x, 179, 9);
            if (x != 448)
                Spar(x, y + 6, x + (x < 448 ? 92 : -92), 179, 8);
            Spar(x - 46, 177, x + 46, 177, 15);
        }
        Rect(42, 186, 812, 5, pitch);
        Rect(42, 186, 812, 1, Iron);
        for (int x = 80; x <= 816; x += 92)
        {
            Rect(x - 8, 168, 17, 16, Deep);
            Rivet(x - 4, 174);
            Rivet(x + 4, 179);
        }
        foreach (int s in new[] { -1, 1 })
        {
            int x = 448 + s * 375;
            Spar(x, 310, x - s * 118, 182, 15);
            Spar(x, 263, x - s * 73, 182, 9);
            Spar(x, 181, x, 534, 21);
            for (int y = 195; y < 510; y += 97)
            {
                Rect(x - 11, y, 24, 11, Deep);
                Rivet(x, y + 5);
            }
            int a = s < 0 ? 16 : 835;
            for (int j = 0; j < 45; j++)
                Plaster(a + j, 156, 548, Lip, Mauve);
            for (int y = 189; y <= 528; y += 20)
            {
                int u = s < 0 ? a : a + 45;
                int blockWidth = rng.Next(16, 33);
                int start = s < 0 ? u : u - blockWidth;
                Rect(start, y, blockWidth, 18, Color.Lerp(Lime, Mauve, rng.Next(2, 7) / 10f));
                Rect(start, y, blockWidth, 2, Lip);
            }
            Rect(a + 3, 236, 39, 64, Dusk);
            Rect(a + 5, 238, 35, 59, blue);
            for (int y = 241; y < 296; y += 5)
                Rect(a + 8, y, 29, 2, patina);
            foreach (int y in new[] { 175, 303, 503, 533 })
            {
                Rect(a - 5, y, 55, 13, Dusk);
                Rect(a - 5, y, 55, 8, Lime);
                Rect(a - 5, y, 55, 2, Lip);
            }
            Rect(a - 5, 516, 55, 17, blue);
        }

        // Raised rolls, curved terracotta courses, timber bargeboards.
        for (int x = 0; x < 896; x++)
        {
            int y = 7 + Math.Abs(448 - x) * 3 / 10;
            Rect(x, y + 29, 1, 11, pitch);
            Rect(x, y + 28, 1, 7, oak);
            Rect(x, y + 30, 1, 2, cut);
            for (int j = 0; j < 4; j++)
            {
                int u = (x + j * 6) % 14, v = y + j * 7;
                Color c = Color.Lerp(Clay, new Color(167, 53, 41), j * .16f + ((x + j * 6) / 14 % 3) * .08f);
                Rect(x, v, 1, 7, u < 2 ? oak : u < 5 ? Color.Lerp(c, cut, .52f) : c);
                Rect(x, v + 6, 1, 1, oak);
                if (u > 1)
                    Rect(x, v + 5, 1, 1, cut);
            }
            Rect(x, y - 4, 1, 6, x % 21 < 2 ? oak : Clay);
            Rect(x, y - 4, 1, 2, cut);
            if (x % 21 < 3)
                Rect(x, y + 36, 3, 7, oak);
        }

        // Dry slip, sleepers and a pair of heavy keel cradles.
        Rect(9, 530, 878, 22, Deep);
        Rect(9, 530, 878, 5, Gold);
        Rect(9, 530, 878, 2, Lime);
        for (int x = 14; x < 880; x += 26)
            Rect(x, 536, 24, 13, Iron);
        for (int x = 210; x < 697; x += 49)
        {
            Rect(x, 519, 44, 11, pitch);
            Rect(x + 3, 521, 38, 6, oak);
            Rect(x + 3, 521, 38, 1, Gold);
        }
        foreach (int x in new[] { 337, 550 })
        {
            Spar(x - 65, 513, x + 29, 459, 11);
            Spar(x + 65, 513, x - 29, 459, 11);
            Spar(x, 459, x, 516, 16);
            Spar(x - 74, 513, x + 74, 513, 12);
            Spar(x - 49, 461, x + 49, 461, 10);
            Rivet(x, 484);
        }

        int Gunwale(int x)
        {
            double d = (x - 442) / 292.0;
            return 341 - (int)(d * d * (x < 442 ? 62 : 82));
        }

        int Keel(int x)
        {
            double d = Math.Max(0, Math.Max((308 - x) / 150.0, (x - 576) / 160.0));
            return 453 - (int)(d * d * d * (x < 442 ? 172 : 190));
        }

        // Exposed futtocks and the dark inner face of the far side.
        for (int x = 158; x <= 736; x++)
        {
            int t = Gunwale(x), b = Keel(x);
            Rect(x, t - 4, 1, b - t + 6, pitch);
            Rect(x, t, 1, b - t, Color.Lerp(oak, pitch, .6f));
            Rect(x, t - 4, 1, 3, Gold);
            for (int j = 9; j < b - t; j += 12)
                Rect(x, t + j, 1, 2, pitch);
        }
        for (int x = 172; x < 733; x += 22)
        {
            int y = Gunwale(x), b = Keel(x);
            int bend = (442 - x) / 17;
            Spar(x, y - 10, x + bend / 2, y + 24, 8);
            Spar(x + bend / 2, y + 24, x + bend, b - 4, 8);
            Rect(x - 4, y - 12, 8, 3, gleam);
        }

        // Strakes stop short of the sheer amidships, leaving the ribs proud.
        for (int x = 158; x <= 736; x++)
        {
            int y = Gunwale(x), b = Keel(x);
            int t = y + Math.Min(51, Math.Max(0, Math.Min((x - 198) / 2, (665 - x) / 2)));
            t = Math.Min(t, b);
            for (int j = t; j <= b; j++)
            {
                int p = j - y, row = p / 10;
                Color c = Color.Lerp(cut, oak, Math.Clamp((j - y) / (float)Math.Max(1, b - y), 0, 1));
                int u = (x + row * 54) % 118;
                if ((x + row * 54) / 118 % 2 == 0)
                    c = Color.Lerp(c, timber, .24f);
                if (p % 10 == 9 || u == 0)
                    c = oak;
                else if (p % 10 == 0)
                    c = Color.Lerp(c, gleam, .48f);
                else if (p % 10 == 5 && (u == 4 || u == 114))
                    c = gleam;
                else if (rng.Next(22) == 0)
                    c = Color.Lerp(c, oak, .2f);
                Rect(x, j, 1, 1, c);
            }
            Rect(x, t - 2, 1, 3, gleam);
            Rect(x, b, 1, 6, pitch);
            Rect(x, b, 1, 3, timber);
            if (b > t + 16)
            {
                Rect(x, b - 13, 1, 6, new Color(26, 69, 85));
                Rect(x, b - 14, 1, 2, patina);
                Rect(x, b - 7, 1, 1, cut);
            }
        }
        Spar(151, 261, 174, 325, 11);
        Spar(707, 349, 742, 238, 12);
        Spar(715, 331, 747, 244, 6);
        for (int x = 211; x < 681; x += 9)
            Rect(x, Keel(x) - 10, 2, 2, gleam);

        // Twin travelling blocks on a continuous overhead rail.
        foreach (int x in new[] { 312, 584 })
        {
            foreach (int j in new[] { -8, -4, 4, 8 })
            {
                Rect(x + j, 183, 2, 72, pitch);
                Rect(x + j, 183, 1, 72, Gold);
            }
            Rect(x - 21, 175, 43, 12, pitch);
            Wheel(x - 10, 185, 9);
            Wheel(x + 10, 185, 9);
            Rect(x - 12, 235, 25, 26, pitch);
            Wheel(x, 247, 12);
            Rect(x - 2, 257, 5, 14, Iron);
            for (int s = -1; s <= 1; s += 2)
            {
                int h = x + s * 29, b = Keel(h);
                Line(x, 265, h, 333, pitch, 6);
                Line(x + 1, 265, h + 1, 333, Gold, 3);
                Line(x + 1, 265, h + 1, 333, Ivory);
                Line(h - 1, 333, h + 3, b + 2, pitch, 8);
                Line(h, 333, h + 4, b + 1, new Color(189, 126, 76), 6);
                Line(h, 333, h + 4, b + 1, gleam, 2);
                Rect(h - 2, 343, 12, 10, Deep);
                Rivet(h + 4, 348);
            }
        }

        // Temporary staging with two short flights along the bow.
        for (int x = 686; x <= 804; x += 59)
        {
            Spar(x, 324, x, 525, 6);
            if (x < 804)
            {
                Spar(x, 364, x + 59, 437, 5);
                Spar(x, 437, x + 59, 364, 5);
                Spar(x, 441, x + 59, 520, 5);
            }
        }
        foreach (int y in new[] { 359, 439 })
        {
            Spar(666, y, 814, y, 8);
            Rect(661, y - 5, 158, 2, gleam);
            for (int x = 686; x <= 804; x += 59)
                Rivet(x, y);
            for (int i = 0; i < 10; i++)
            {
                int x = 738 + i * 7, v = y + 72 - i * 8;
                Rect(x, v, 12, 5, pitch);
                Rect(x, v, 12, 2, cut);
            }
            Spar(739, y + 76, 804, y + 5, 4);
        }
        Spar(682, 326, 808, 326, 4);
        Rect(696, 328, 27, 24, blue);
        Rect(698, 328, 5, 24, patina);
        for (int x = 696; x < 723; x += 4)
            Rect(x, 351, 2, rng.Next(2, 5), patina);
        for (int x = 780; x < 801; x += 8)
        {
            Rect(x, 339, 6, 14, Iron);
            Rect(x - 1, 338, 8, 2, gleam);
        }

        // A tool board, long workbench, capstan and seasoning stock.
        Rect(88, 411, 122, 69, pitch);
        for (int x = 91; x < 209; x += 9)
            Rect(x, 414, 8, 60, oak);
        Rect(90, 421, 116, 3, Gold);
        for (int x = 99; x < 201; x += 16)
        {
            int v = 438 + rng.Next(5, 20);
            Rect(x - 1, 425, 4, v - 425, cut);
            Rect(x - 6, 425, 14, 5, Iron);
            Rect(x - 6, 425, 14, 1, Lime);
            if (x % 3 == 0)
                Rect(x - 2, v - 8, 6, 11, Iron);
        }
        Spar(101, 486, 101, 526, 8);
        Spar(202, 486, 202, 526, 8);
        Spar(90, 485, 215, 485, 10);
        Spar(101, 512, 199, 512, 5);
        Rect(148, 472, 40, 7, Lime);
        Rect(170, 475, 16, 21, Lime);
        for (int y = 476; y < 492; y += 4)
            Rect(173, y, 11, 2, Iron);
        for (int j = 0; j < 4; j++)
        {
            int x = 618 + j * 4, y = 523 - j * 9;
            Rect(x, y, 101 - j * 8, 8, timber);
            Rect(x, y, 101 - j * 8, 2, cut);
            Rect(x, y, 9, 7, Gold);
            Rect(x + 3, y + 3, 3, 2, oak);
        }
        for (int x = 395; x <= 490; x += 16)
        {
            Rect(x, 506, 15, 24, oak);
            Rect(x, 506, 15, 3, cut);
            Rect(x, 523, 15, 2, Gold);
        }
        Spar(224, 522, 287, 522, 9);
        Spar(237, 490, 237, 517, 9);
        Spar(279, 484, 279, 517, 9);
        for (int j = 0; j < 9; j++)
            Rect(244 + j * 4, 466, 3, 34, j % 2 == 0 ? Gold : Brass);
        Wheel(237, 484, 23);
        Line(235, 483, 216, 465, Iron, 4);
        Rivet(216, 465);
        for (int j = 0; j < 5; j++)
            Spar(99 + 8 * j, 386, 101 + 13 * j, 316 - j * 11, 5);
        Spar(94, 385, 169, 385, 6);

        // Enamel pendant shades, task lights and drifting sawdust.
        foreach (int x in new[] { 168, 448, 728 })
        {
            int y = x == 448 ? 263 : 224;
            Rect(x - 1, 186, 3, y - 189, pitch);
            Rect(x, 188, 1, y - 191, Iron);
            Spill(x, y + 18, 138, .53f);
            Spill(x, y + 56, 118, .35f);
            LanternGlass(x, y + 6);
            for (int j = 0; j < 11; j++)
            {
                Rect(x - 6 - j, y - 10 + j, 13 + j * 2, 1, j < 8 ? pitch : blue);
                Rect(x - 5 - j, y - 10 + j, 4, 1, patina);
            }
            Rect(x - 17, y, 35, 2, Gold);
            Rect(x - 14, y + 2, 29, 1, Lip);
            for (int j = 0; j < 34; j++)
            {
                int u = x + rng.Next(-66, 66), v = y + rng.Next(12, 119);
                int k = u + v * Width;
                Rect(u, v, 1, 1, Color.Lerp(Pixels[k], gleam, .52f));
            }
        }
        Spar(578, 501, 617, 501, 5);
        Spar(585, 502, 585, 527, 6);
        Spar(608, 502, 608, 527, 6);
        foreach (var (x, y) in new[] { (115, 468), (444, 319), (704, 313), (730, 427), (595, 491) })
        {
            Spill(x, y, 85, .55f);
            if (x != 444)
                LanternGlass(x, y);
        }
        foreach (int x in new[] { 38, 857 })
        {
            Rect(x - 7, 327, 15, 38, Dusk);
            Rect(x - 4, 330, 9, 32, Brass);
            LanternGlass(x, 348);
        }
    }
}
