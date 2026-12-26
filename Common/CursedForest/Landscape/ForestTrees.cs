using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Terraria;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void Grove()
    {
        // Distant woods, irregular clearings and a lower tier of coppiced trees.
        Random rng = new(793);
        for (int x = 86; x < Width - 70; x += rng.Next(22, 43))
        {
            int height = rng.Next(69, 186);
            Tree(x, Floor - height, rng.Next(2, 5), false, rng);
        }
        for (int x = 85; x < Width - 74; x += rng.Next(33, 61))
            Tree(x, Floor - rng.Next(20, 59), rng.Next(3, 6), false, rng);

        foreach (int x in new[] { 120, 183, 343, 467, 533, 638, 708, 754, 922, 999, 1067, 1143, 1262, 1333, 1431, 1500 })
            Tree(x, Floor - rng.Next(56, 108), rng.Next(4, 8), true, rng);
    }

    private static void Tree(int x, int top, int radius, bool solid, Random rng)
    {
        int fork = Floor - rng.Next(32, 43);
        int lean = rng.Next(-11, 12);
        int Axis(int y) => x + (Floor - y) * lean / (Floor - top) +
            (int)(3 * Math.Sin(x + y * .074) + 1.6 * Math.Cos(y * .13));
        for (int y = top; y < Floor; y++)
        {
            int center = Axis(y);
            int width = Math.Min(radius, 1 + (y - top) / 7) + Math.Max(0, y - Floor + 14) / 2;
            for (int dx = -width; dx <= width; dx++)
            {
                int i = center + dx;
                if (y >= Surface(i))
                    continue;
                Wall(i, y, dx < -width / 2 || dx > width / 3 ? Heartwood : WallOf<ForestOldGrowth>());
                if (solid && y <= fork)
                    Bough(i, y, Bark);
            }
        }

        // Crooked, forked scaffolds grow both ways. Smaller sprays fill
        // negative space at the bends rather than capping vertical poles.
        int side = rng.Next(2) * 2 - 1;
        for (int y = top; y <= (solid ? fork : Floor - 16); y += rng.Next(10, 19))
        {
            int length = side * rng.Next(11, 32), rise = rng.Next(5, 17);
            Limb(Axis(y), y, length, rise, radius / 2 + 1, solid, rng);
            side = -side;
        }
        Limb(Axis(top), top, -side * 13, 14, 2, solid, rng);
        if (solid)
        {
            Limb(Axis(fork), fork, side * 19, 7, 4, true, rng);
            Limb(Axis(fork), fork, -side * 24, 9, 4, true, rng);
        }
        foreach (int dir in new[] { -1, 1 })
            for (int k = 1; k <= radius * 4; k++)
            {
                int i = x + dir * k;
                int lift = (int)(9 * Math.Pow(1 - k / (radius * 4.0), 2));
                for (int y = Surface(i) - lift; y < Surface(i); y++)
                    Wall(i, y, k < radius * 2 ? Heartwood : WallOf<ForestOldGrowth>());
            }
    }

    private static void Bough(int x, int y, ushort type)
    {
        // Keep the walking route, drop from the spring and lookout platforms open.
        if (y > Floor - 27 || (x >= Hollow - 14 && x <= Altar + 17 && y >= Canopy - 24 && y <= Canopy + 26)
            || x >= Altar + 17 && x <= Altar + 31 && y >= Canopy - 9)
        {
            if (type == Bark)
                Wall(x, y, WallOf<ForestOldGrowth>());
            else
                Wall(x, y, type == TileOf<ForestMaple>() ? WallOf<ForestLeaves>() : WallOf<ForestHaze>());
            return;
        }
        if (!Main.tile[x, y].HasTile || type == Bark)
            Block(x, y, type);
    }

    private static void Limb(int x, int y, int length, int rise, int radius, bool solid, Random rng)
    {
        int span = Math.Abs(length);
        int HeightAt(int k) => y - (int)(k * k * rise / (float)(span * span) + Math.Sin(k * .36 + x) * 1.25);
        for (int k = 0; k <= span; k++)
        {
            int i = x + Math.Sign(length) * k;
            int w = 1 + radius * (span - k) / span;
            for (int j = HeightAt(k) - w; j <= HeightAt(k) + w; j++)
            {
                if (solid)
                    Bough(i, j, Bark);
                else
                    Wall(i, j, k % 9 <= 1 ? Heartwood : WallOf<ForestOldGrowth>());
            }
        }
        int split = x + length / 2;
        for (int k = 0; k < rise; k++)
        {
            int i = split + Math.Sign(length) * k / 3, j = HeightAt(span / 2) - k;
            if (solid)
                Bough(i, j, Bark);
            else
                Wall(i, j, Heartwood);
        }
        Spray(x + length, HeightAt(span), rng.Next(8, 14), solid, rng);
        Spray(split + Math.Sign(length) * rise / 3, HeightAt(span / 2) - rise, rng.Next(5, 9), solid, rng);
    }

    private static void Spray(int x, int y, int span, bool solid, Random rng)
    {
        int tilt = rng.Next(-4, 5);
        for (int k = -span; k <= span; k++)
        {
            int band = (int)((span - Math.Abs(k)) * .49 + Math.Sin(k * .57 + x) * 1.6) + rng.Next(2, 5);
            int center = y + tilt * k / span + (int)(Math.Cos(k * .32 + y) * 1.5);
            for (int h = -band; h <= band; h++)
            {
                bool warm = h < (int)(Math.Sin(k * .51 + x) * 2) - 1;
                if (solid)
                    Bough(x + k, center + h, warm ? TileOf<ForestMaple>() : TileOf<ForestSumac>());
                else
                    Wall(x + k, center + h, warm ? WallOf<ForestLeaves>() : WallOf<ForestHaze>());
            }
        }
    }

    private static void Crown(int x, int y, int span)
    {
        Random rng = new(x + 7 * y);
        foreach (int side in new[] { -1, 1 })
        {
            Limb(x, y, side * span, rng.Next(7, 17), 5, true, rng);
            Limb(x, y - 3, side * span * 2 / 3, rng.Next(17, 26), 4, true, rng);
            Limb(x, y - 4, side * rng.Next(7, 17), rng.Next(23, 32), 5, true, rng);
        }
    }

    private static void Trunk(int center, int width, int top, int bottom)
    {
        for (int y = top; y <= bottom; y++)
        {
            int taper = Math.Clamp((Floor - 43 - y) / 4, 0, Math.Max(0, width - 14));
            int radius = width - taper;
            int left = radius + (int)(2 + Math.Sin(y * .11 + center) * 2 + Math.Cos(y * .25));
            int right = radius + (int)(2 + Math.Sin(y * .17 - center) + Math.Cos(y * .08) * 2);
            if (y >= Floor - 13)
                left = right = width;
            for (int dx = -left; dx <= right; dx++)
            {
                int x = center + dx;
                if (Math.Abs(dx) < radius)
                    Wall(x, y, Heartwood);
                float grain = dx + 2.3f * MathF.Sin(y * .077f + dx * .31f) + 1.1f * MathF.Sin(y * .13f + center);
                bool shaded = Math.Abs(dx) < radius - 1 && y < Floor - 14 &&
                    (Math.Abs(grain + 2) % 13 < 2.5f || dx > radius * .62f);
                Block(x, y, shaded ? TileOf<ForestRind>() : Bark);
            }
        }
    }

    private static void Gate(int center, int width)
    {
        Trunk(center, width, Sky + 48, center == East ? WaterLine + 4 : Floor - 1);
        Crown(center, Sky + 48, 49);
        Crown(center, Canopy + 36, 42);
        Crown(center, Floor - 31, 29);
        Random rng = new(center);
        for (int y = Sky + 64; y < Floor - 50; y += rng.Next(21, 44))
            Limb(center, y, (rng.Next(2) * 2 - 1) * rng.Next(24, 52), 19, 4, true, rng);
        foreach (int side in new[] { -1, 1 })
        {
            int x = center + side * (width + 5);
            if (center == West)
            {
                Prop<ForestIdol>(x, Floor);
                Post(x + side * 3, Floor, 7, 2);
            }
            else
            {
                // Two overhanging roots frame the dive. Keep the opening
                // beneath the submerged trunk clear for the forced crossing.
                for (int dx = 0; dx <= 12; dx++)
                {
                    int lift = 12 - dx * dx / 16;
                    int i = center + side * (width + dx);
                    for (int j = Floor - lift - 8 + dx / 2; j <= Floor - lift; j++)
                        Wall(i, j, Heartwood);
                }
                Pendant(x, Floor - 13, 4, 2);
                Prop<ForestTangle>(x + side * 4, Floor - 3, 2);
                Prop<ForestIdol>(center + side * 33, Floor);
            }
        }
    }

    private static void RootChamber()
    {
        const int radius = 32;
        Trunk(Heart, radius, Canopy - 32, Floor - 1);
        Crown(Heart, Canopy - 32, 57);
        Crown(Heart, Floor - 38, 45);
        for (int dx = -radius - 6; dx <= radius + 6; dx++)
        {
            int height = Math.Abs(dx) > 27 ? 10 : 35 - dx * dx / 54 + (int)(1.8 * Math.Sin(dx * .46));
            int x = Heart + dx;
            for (int y = Floor - height; y < Floor; y++)
            {
                Main.tile[x, y].ClearTile();
                int level = y - Floor + height;
                Wall(x, y, level < 3 + Math.Abs(dx) % 4 || (Math.Abs(dx) + (Floor - y) / 4) % 26 < 3
                    ? WallOf<ForestOldGrowth>() : Heartwood);
            }
            if (Math.Abs(dx) is 23 or 16 or 7)
                Pendant(x, Floor - height, 4 + Math.Abs(dx) / 4, 2);
        }
        foreach (int side in new[] { -1, 1 })
        {
            Prop<ForestTangle>(Heart + side * 11, Floor - 22, side < 0 ? 0 : 2);
            Prop<ForestTangle>(Heart + side * 19, Floor - 16, 1);
            Prop<ForestPalm>(Heart + side * 10, Floor - 12 + side, side < 0 ? 1 : 0);
            Prop<ForestPalm>(Heart + side * 14, Floor - 9 - 2 * side, 2);
            Prop<ForestPalm>(Heart + side * 6, Floor - 6 - side, 0);
            Post(Heart + side * 26, Floor, 7);
            Prop<ForestIdol>(Heart + side * 21, Floor);
            Prop<ForestSpore>(Heart + side * 18, Floor);
            Prop<ForestBanner>(Heart + side * 25, Floor - 9, 1);
        }
        Prop<ForestEffigy>(Heart, Floor - 14);
        for (int x = Heart - 4; x <= Heart + 4; x += 4)
            for (int y = Floor - 36; y < Floor - 25; y++)
                Prop<ForestStay>(x, y + 1);
    }

    private static void Climb()
    {
        Trunk(Hollow, 13, Canopy - 30, Floor - 1);
        Crown(Hollow, Canopy - 30, 42);
        for (int y = Canopy - 10; y < Floor; y++)
        {
            int gap = y >= Floor - 10 ? 19 : 8;
            for (int dx = -gap; dx <= gap; dx++)
            {
                Main.tile[Hollow + dx, y].ClearTile();
                Wall(Hollow + dx, y, Math.Abs(dx) >= 7 ? WallOf<ForestOldGrowth>() : Heartwood);
            }
            if (y >= Canopy - 6)
                foreach (int offset in new[] { -3, 3 })
                    Prop<ForestVine>(Hollow + offset, y + 1, y % 3);
        }
        for (int lift = 4; lift < Floor - Canopy; lift += 4)
        {
            int side = lift % 8 == 0 ? 1 : -1;
            for (int dx = -2; dx <= 8; dx++)
                Block(Hollow + side * dx, Floor - lift, Deck);
            if (lift % 12 == 4)
                Lantern(Hollow + side * 7, Floor - lift - 3);
            else if (lift % 12 == 8 && lift < Floor - Canopy - 4)
                Prop<ForestSpore>(Hollow + side * 6, Floor - lift, lift % 3);
        }
        foreach (int side in new[] { -1, 1 })
            Post(Hollow + side * 12, Floor, 7);
    }
}
