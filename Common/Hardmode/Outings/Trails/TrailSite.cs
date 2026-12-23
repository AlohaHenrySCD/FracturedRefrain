using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.Outings;

internal static class TrailSite
{
    private const int SpanX = 18, SpanY = 12;

    private static int Ground(int type) => type switch
    {
        TileID.Sandstone or TileID.HardenedSand or TileID.CorruptSandstone or TileID.CrimsonSandstone or
        TileID.HallowSandstone or TileID.CorruptHardenedSand or TileID.CrimsonHardenedSand or
        TileID.HallowHardenedSand or TileID.Sand => 0,
        TileID.SnowBlock or TileID.IceBlock or TileID.CorruptIce or TileID.HallowedIce or TileID.FleshIce => 1,
        TileID.JungleGrass or TileID.CrimsonJungleGrass or TileID.CorruptJungleGrass => 2,
        _ => -1
    };

    // Count real blocks on the host, independent of client-reported zone flags.
    internal static int Region(Point center)
    {
        if (!WorldGen.InWorld(center.X, center.Y, 32) || center.Y <= Main.worldSurface ||
            center.Y >= Main.UnderworldLayer) return -1;

        int sand = 0, ice = 0, jungle = 0;
        for (int x = center.X - 28; x <= center.X + 28; x++)
        for (int y = center.Y - 20; y <= center.Y + 20; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasUnactuatedTile) continue;
            switch (Ground(tile.TileType))
            {
                case 0: sand++; break;
                case 1: ice++; break;
                case 2: jungle++; break;
            }
        }

        if (jungle >= 16 && jungle * 6 > Math.Max(sand, ice)) return 2;
        if (ice >= 120 && ice > sand) return 1;
        return sand >= 120 ? 0 : -1;
    }

    internal static bool Open(Point p)
    {
        for (int x = p.X; x <= p.X + 1; x++)
        for (int y = p.Y - 1; y <= p.Y + 1; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.LiquidAmount != 0 && tile.LiquidType is LiquidID.Lava or LiquidID.Shimmer ||
                tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                return false;
        }
        return true;
    }

    internal static bool BasketClear(Point p) => Open(new Point(p.X, p.Y - 2));

    internal static bool Ledge(Point p, int route)
    {
        Tile floor = Main.tile[p.X, p.Y + 2];
        return floor.HasUnactuatedTile && Main.tileSolid[floor.TileType] &&
            (route != 1 || Ground(floor.TileType) == 1);
    }

    // A flood of 2x3 player spaces excludes pockets behind walls. Prefer ledges
    // to mid-air locations and require snow or ice directly below each print.
    internal static bool Layout(Point center, TrailRun run)
    {
        var candidates = new List<Point>();
        var queue = new Queue<Point>();
        var seen = new HashSet<Point>();

        void Visit(Point point)
        {
            if (Math.Abs(point.X - center.X) <= SpanX && Math.Abs(point.Y - center.Y) <= SpanY &&
                point.Y > Main.worldSurface && point.Y < Main.UnderworldLayer &&
                seen.Add(point) && Open(point))
                queue.Enqueue(point);
        }

        // The player's center tile can be in either column of the opening.
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 0; dx++)
            Visit(new Point(center.X + dx, center.Y + dy));

        while (queue.TryDequeue(out Point p))
        {
            if (Ledge(p, run.Route)) candidates.Add(p);
            Visit(new Point(p.X - 1, p.Y));
            Visit(new Point(p.X + 1, p.Y));
            Visit(new Point(p.X, p.Y - 1));
            Visit(new Point(p.X, p.Y + 1));
        }
        return Arrange(candidates, run);
    }

    private static int Squared(Point a, Point b)
    {
        Point d = a - b;
        return d.X * d.X + d.Y * d.Y;
    }

    internal static bool Arrange(List<Point> candidates, TrailRun run)
    {
        if (candidates.Count < run.Count) return false;
        Point[] points = run.Points;
        if (run.Route == 2)
        {
            // Keep the basket between the vines even after it rises two tiles.
            Point left = candidates[0], right = left;
            foreach (Point p in candidates)
            {
                if (p.X < left.X) left = p;
                if (p.X > right.X) right = p;
            }
            foreach (Point basket in candidates)
            {
                if (basket.X - left.X < 3 || right.X - basket.X < 3 || !BasketClear(basket)) continue;
                (points[0], points[1], points[2]) = (left, right, basket);
                return true;
            }
            return false;
        }

        points[0] = candidates[0];
        for (int i = 1; i < run.Count; i++)
        {
            int best = -1;
            foreach (Point p in candidates)
            {
                int separation = Squared(points[0], p);
                for (int j = 1; j < i; j++) separation = Math.Min(separation, Squared(points[j], p));
                if (separation < 9) continue;

                if (run.Route == 0 && i == 2)
                {
                    Point a = points[1] - points[0], b = p - points[0];
                    int area = Math.Abs(a.X * b.Y - b.X * a.Y);
                    if (area < 8) continue;
                    separation += area;
                }

                if (separation > best)
                {
                    points[i] = p;
                    best = separation;
                }
            }
            if (best < 0) return false;
        }

        if (run.Route == 1)
        {
            // Visit the closest remaining print, starting at the opening.
            for (int i = 1; i < points.Length; i++)
            for (int j = i + 1; j < points.Length; j++)
                if (Squared(points[i - 1], points[j]) < Squared(points[i - 1], points[i]))
                    (points[i], points[j]) = (points[j], points[i]);
        }
        return true;
    }
}
