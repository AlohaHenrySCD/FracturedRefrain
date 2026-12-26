using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void Grove(int x)
    {
        int top = Floor - 30 - x % 48;
        int radius = 2 + x % 4;
        for (int y = top; y < Floor; y++)
        {
            int bend = (int)(3 * Math.Sin((y + x) * .078));
            int width = radius + Math.Max(0, 9 - (Floor - y)) / 2;
            for (int dx = -width; dx <= width; dx++)
                if (y < Surface(x + bend + dx))
                    Wall(x + bend + dx, y, WallID.LivingWoodUnsafe, dx < 0 ? PaintID.BrownPaint : PaintID.GrayPaint);
        }
        Leaves(x, top, 19 + x % 11, 9, false);
        Leaves(x - 10, top + 7, 13, 7, false);
        Leaves(x + 12, top + 4, 15, 8, false);

        // Bring the first layer of foliage and a few swinging decks within
        // sight of the forest floor. Keep the drop east of the spring clear.
        if (x <= West + 35 || Math.Abs(x - Hollow) < 32 || x >= Heart - 54 && x <= Altar + 50 ||
            x >= TunnelLeft - 30 && x <= TunnelRight + 15 || x >= Shore - 44)
            return;
        int branch = Floor - 28 - x % 8;
        Trunk(x, radius, top, branch);
        for (int dx = -15; dx <= 15; dx++)
            for (int dy = 0; dy <= 2; dy++)
                Block(x + dx, branch - dy - dx * dx / 27, Bark);
        foreach (int side in new[] { -1, 1 })
            Leaves(x + side * 16, branch - 7, 11, 7, true);
        if (x > Hollow && x < Heart)
            HangingDeck(x, branch - 1);
    }

    private static void Leaves(int cx, int cy, int rx, int ry, bool solid)
    {
        for (int dx = -rx; dx <= rx; dx++)
        {
            double arc = Math.Sqrt(1 - (double)(dx * dx) / (rx * rx));
            int half = (int)(ry * arc + Math.Sin(dx * .62 + cx) * 1.7);
            for (int dy = -half; dy <= half; dy++)
            {
                int x = cx + dx, y = cy + dy;
                byte tone = dy > half / 3 ? PaintID.RedPaint :
                    dy < -half / 2 && cx % 2 == 0 ? PaintID.YellowPaint : PaintID.OrangePaint;
                if (solid)
                {
                    if (!Main.tile[x, y].HasTile)
                        Block(x, y, TileID.LeafBlock, tone);
                }
                else
                    Wall(x, y, WallID.LivingLeaf, tone);
            }
        }
    }

    private static void Crown(int x, int top, int span)
    {
        for (int k = -2; k <= 2; k++)
        {
            int length = span * k / 2, rise = 36 - Math.Abs(k) * 7;
            for (int step = 0; step <= span; step++)
            {
                float t = step / (float)span;
                int bx = x + (int)(length * t), by = top - (int)(rise * t * t);
                int width = 4 - step * 3 / span;
                for (int dx = -width; dx <= width; dx++)
                    for (int dy = -width; dy <= width; dy++)
                        Block(bx + dx, by + dy, Bark);
            }
            Leaves(x + length, top - rise, 20 + Math.Abs(k), 11 + k, true);
            Leaves(x + length - 7, top - rise - 9, 14, 8, true);
        }
    }

    private static void Trunk(int center, int width, int top, int bottom)
    {
        for (int y = top; y <= bottom; y++)
        {
            int taper = Math.Clamp((Floor - 38 - y) / 7, 0, Math.Max(0, width - 12));
            int radius = width - taper;
            for (int dx = -radius; dx <= radius; dx++)
            {
                int x = center + dx;
                if (Math.Abs(dx) < radius)
                    Wall(x, y, Heartwood);
                byte paint = (dx + (int)(Math.Sin(y * .08 + center) * 2)) % 7 == 0 ? PaintID.BrownPaint : PaintID.None;
                Block(x, y, Bark, paint);
            }
        }
    }

    private static void Gate(int center, int width)
    {
        Trunk(center, width, Sky + 48, center == East ? WaterLine + 4 : Floor - 1);
        Crown(center, Sky + 48, 49);
        Crown(center, Canopy + 36, 42);
        Crown(center, Floor - 19, 29);
        foreach (int side in new[] { -1, 1 })
            Post(center + side * (width + 2), Floor, 8);
    }

    private static void RootChamber()
    {
        const int radius = 32;
        Trunk(Heart, radius, Canopy - 23, Floor - 1);
        Crown(Heart, Canopy - 23, 57);

        // Cut both low arches all the way through, leaving the real bark wall.
        for (int dx = -radius; dx <= radius; dx++)
        {
            int height = Math.Abs(dx) > 27 ? 10 : 36 - dx * dx / 67;
            int x = Heart + dx;
            for (int y = Floor - height; y < Floor; y++)
            {
                Main.tile[x, y].ClearTile();
                Wall(x, y, Heartwood, PaintID.BrownPaint);
            }
            if (Math.Abs(dx) is 24 or 16 or 7)
                Lantern(x, Floor - height, PaintID.PurplePaint);
        }
        foreach (int side in new[] { -1, 1 })
        {
            Post(Heart + side * 26, Floor, 7);
            Lantern(Heart + side * 17, Floor - 12, PaintID.PurplePaint);
        }
    }

    private static void Climb()
    {
        const int width = 13;
        Trunk(Hollow, width, Canopy - 18, Floor - 1);
        Crown(Hollow, Canopy - 18, 42);
        for (int y = Canopy - 10; y < Floor; y++)
        {
            int gap = y >= Floor - 9 ? width : 8;
            for (int dx = -gap; dx <= gap; dx++)
            {
                Main.tile[Hollow + dx, y].ClearTile();
                Wall(Hollow + dx, y, Heartwood);
            }
            if (y >= Canopy - 6)
                foreach (int offset in new[] { -3, 3 })
                    Block(Hollow + offset, y, (ushort)ModContent.TileType<ForestVine>());
        }

        // Vanilla climbing works across a single platform with rope immediately
        // above and below. Alternating landings also form a route by jumping.
        for (int lift = 4; lift < Floor - Canopy; lift += 4)
        {
            int side = lift % 8 == 0 ? 1 : -1;
            for (int dx = -2; dx <= 8; dx++)
                Block(Hollow + side * dx, Floor - lift, TileID.Platforms);
            if (lift % 12 == 4)
                Lantern(Hollow + side * 7, Floor - lift - 3);
        }
        foreach (int side in new[] { -1, 1 })
            Post(Hollow + side * 12, Floor, 7);
    }
}
