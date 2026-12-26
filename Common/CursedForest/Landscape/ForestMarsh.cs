using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Terraria;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void Marsh()
    {
        ushort mud = WallOf<ForestMud>();
        for (int x = TunnelLeft + 1; x < TunnelRight; x++)
        {
            Block(x, WaterLine - 1, Deck);
            if (Math.Abs(x - East) <= 6)
                Wall(x, WaterLine - 1, Heartwood);
            for (int y = WaterLine; y < Surface(x); y++)
                Wall(x, y, mud);
        }
        foreach (int side in new[] { -1, 1 })
        {
            Prop<ForestReed>(East + side * 23, WaterLine + 5);
            Prop<ForestLily>(East + side * 19, WaterLine + 2);
            Prop<ForestTangle>(East + side * 3, WaterLine + 11, 2);
            Prop<ForestSpore>(East + side * 12, PoolBottom, 1);
            Prop<ForestIdol>(East + side * 6, PoolBottom);
            Lantern(East + side * 8, WaterLine + 6, 1);
        }
        foreach (int center in Pools)
        {
            for (int x = center - 13; x <= center + 13; x++)
                for (int y = WaterLine; y < Surface(x); y++)
                    Wall(x, y, mud);
            Prop<ForestReed>(center - 17, WaterLine);
            Prop<ForestReed>(center + 17, WaterLine, 1);
            // A fallen trunk, uneven rock steps or a suspended crossing.
            int variant = Array.IndexOf(Pools, center) % 3;
            if (variant == 2)
            {
                Platform(center - 13, center + 13, Floor - 2);
                Bridge(center - 14, center + 14, Floor - 2);
                Prop<ForestLily>(center - 4, WaterLine + 1, center % 2);
                Prop<ForestLily>(center + 4, WaterLine + 1, 1 - center % 2);
                foreach (int offset in new[] { -7, 7 })
                    Pillar(center + offset, Floor - 1, Surface(center + offset));
                continue;
            }
            Prop<ForestLily>(center - 3, WaterLine + 1, center % 2);
            Prop<ForestLily>(center + 3, WaterLine + 1, 1 - center % 2);
            for (int k = -2; k <= 2; k++)
            {
                int x = center + k * 5;
                int floor = Floor - 1 - (variant == 0 ? 0 : (2 - Math.Abs(k)));
                if (Math.Abs(k) == 1 && variant == 0)
                    Platform(x + Math.Sign(k) - 1, x + Math.Sign(k) + 1, floor);
                else
                    Platform(x - 1, x + 1, floor);
                Pillar(x, floor + 1, Surface(x), variant);
            }
        }
        foreach (int x in new[] { TunnelLeft - 3, TunnelRight + 3, Shore - 6, Shore + 6 })
            Post(x, Floor, 5);
        Prop<ForestSnag>(Shore + 13, Floor);
        Prop<ForestHearth>(Shore + 9, Floor);
        Prop<ForestBanner>(Shore - 10, Floor - 3);
        Pillar(Shore - 10, Floor - 3, Floor);
        Prop<ForestShield>(Shore + 19, Floor - 1);
        Pillar(Shore + 19, Floor - 1, Floor);
    }

    private static void Outposts()
    {
        // A broken sanctuary with a short switchback on its western flank.
        const int relic = 1061;
        for (int x = relic - 10; x <= relic + 10; x++)
        {
            int span = Math.Abs(x - relic), top = 431 + (x * 3 % 7) - 4;
            if (span >= 7)
            {
                for (int y = top; y < Surface(x); y++)
                    Wall(x, y, WallOf<ForestMasonry>());
                if (span == 8)
                    Pillar(x, 431, Surface(x), 1);
                // The broken western edge leaves a wide jump-through gap.
                if (x > relic || span >= 9)
                    for (int y = 426 + (x % 3); y < 430; y++)
                        Block(x, y, TileOf<ForestRuins>());
            }
            if (span < 7)
                for (int y = 431; y < 437 - span / 2; y++)
                    Wall(x, y, WallOf<ForestPlanks>());
        }
        Platform(1050, 1072, 430);
        Prop<ForestBanner>(1061, 437, 1);
        Prop<ForestIdol>(1057, Floor, 1);
        Lantern(1056, 433, 2);
        Lantern(1066, 433, 2);
        for (int k = 0; k < 5; k++)
            Step(1035 + k * 5, 446 - k * 4);

        Lookout(671, 434, 9);
        for (int k = 0; k < 4; k++)
            Step(649 + k * 5, 446 - k * 4);
        Prop<ForestBanner>(674, 441);
        Prop<ForestHearth>(671, Surface(671));
        Step(680, 438);
        Step(684, 442);
        Step(690, 446);
        foreach ((int x, int y) in new[] { (468, 437), (541, 432), (730, 433), (901, 436), (980, 431), (1139, 434), (1307, 436) })
        {
            Lookout(x, y, 7);
            Prop<ForestSnag>(x - 2, y, x % 2);
            Prop<ForestSpore>(x + 3, y, x % 3);
            for (int k = 1; y + 4 * k < Math.Min(Floor - 2, Surface(x - k * 4)); k++)
                Step(x - k * 4, y + 4 * k);
        }
    }

    private static void Undergrowth()
    {
        Random rng = new(136);
        for (int x = 65; x < Width - 66; x += rng.Next(3, 6))
        {
            if (x >= 185 && x <= 321 || Math.Abs(x - Heart) < 32 ||
                Math.Abs(x - Hollow) < 11 || Math.Abs(x - Shore) < 5 ||
                Math.Abs(x - (Altar + 20)) < 4 || Math.Abs(x - (Hollow + 24)) < 4)
                continue;
            int ground = Surface(x);
            if (ground > Floor || ground != Surface(x - 1) || ground != Surface(x + 1))
                continue;
            switch (rng.Next(10))
            {
                case 0 when ground == Surface(x - 2) && ground == Surface(x + 2):
                    Prop<ForestSnag>(x, ground, rng.Next(2));
                    break;
                case 1 or 2 or 3:
                    Prop<ForestSpore>(x, ground, rng.Next(3));
                    break;
                default:
                    Prop<ForestFern>(x, ground, rng.Next(4));
                    break;
            }
        }
        // Find actual lower edges. Nothing can grow through another object,
        // the bath's return shaft, the four chimes or a street-level player.
        ushort maple = TileOf<ForestMaple>(), sumac = TileOf<ForestSumac>();
        for (int x = 66; x < Width - 66; x++)
            for (int y = Sky; y < Floor - 27; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType != maple && t.TileType != sumac && t.TileType != Bark ||
                    Main.tile[x, y + 1].HasTile || x >= 330 && x <= 346 && y >= 412 ||
                    x >= 1054 && x <= 1068 && y >= 410 ||
                    x >= Hollow - 16 && x <= Altar + 31 && y >= Canopy - 36)
                    continue;
                if (rng.Next(7) == 0)
                    Prop<ForestMantle>(x, y + 5, rng.Next(3));
                else if (rng.Next(5) == 0)
                {
                    int length = rng.Next(3, Math.Min(14, Floor - y - 14));
                    for (int k = 1; k <= length; k++)
                        if (!Prop<ForestIvy>(x, y + k + 1, k == length ? 3 : rng.Next(3)))
                            break;
                }
            }
    }
}
