using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Tiles.ShamanGrove;
using FracturedRefrain.Content.Walls.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.Harbor.HarborMap;
using static Terraria.ModLoader.ModContent;

namespace FracturedRefrain.Common.ShamanGrove;

internal static partial class Grove
{
    internal const byte Region = 3;
    internal static bool Active => HarborMap.Active && HarborSystem.HasGrove;
    // WorldFile restores the saved width before mod data. The 7200-wide test
    // maps with the same expansion bit still have their six-pool shoreline.
    internal static bool DeepForest => HarborSystem.WideShore && Main.maxTilesX >= WorldWidth;
    internal static int West => DeepForest ? 6200 : 4050;
    internal static int East => DeepForest ? 8000 : 5060;
    internal static int Center => (West + East) / 2;
    internal const int Radius = 150, Stair = 142, Rise = 40, Deck = Ground - Rise;
    internal static int Current => HarborSystem.WideShore && !DeepForest ? 32 : 96;
    internal static int ShoreLeft => DeepForest ? 6510 : HarborSystem.WideShore ? 4216 : 4280;
    internal static int ShoreRight => DeepForest ? 7690 : HarborSystem.WideShore ? 4894 : 4816;
    internal static bool InRegion(int x) => x >= West && x < East;
    internal const int Water = Ground + 3;
    internal const int Secret = Count + 5;
    internal static Point Pier => new(ShoreRight + 14, Ground);
    internal static Point Fire => new(Center + 16, Ground);
    internal static Point Altar => new(Interior(Secret).Center.X, Entry(Secret).Y - 2);
    internal static Point NeonCenter => new(6400, 220);
    internal static Rectangle NeonRoom => SkyAiLayout.Protection(NeonCenter);
    internal static Point NeonEntry => NeonCenter + new Point(-6, 40);
    internal static Point NeonExit => NeonCenter + new Point(-15, 40);
    internal static Point[] NeonLandings =>
    [
        NeonEntry,
        NeonCenter + new Point(0, 21),
        NeonCenter + new Point(-42, 4),
        NeonCenter + new Point(42, 4),
        NeonCenter + new Point(0, -13)
    ];
    internal static bool Village(int x) => Math.Abs(x - Center) <= Radius;
    internal static bool Forest(int x) => x >= ShoreLeft && x < ShoreRight;
    internal static float Mist(float x) => MathHelper.SmoothStep(0, 1,
        Math.Clamp(1 + Math.Min(x - ShoreLeft, ShoreRight - x) / 42f, 0, 1));

    internal static float Mist(Vector2 center)
    {
        float x = center.X / 16;
        float depth = center.Y / 16 - Surface((int)x);
        return Mist(x) * MathHelper.SmoothStep(1, 0, Math.Clamp(depth / 14, 0, 1));
    }

    internal static bool NearDoor(Player player, int id) =>
        HarborSystem.Near(player, Door(id), id == Secret ? 3 : 6);

    // Heights above the threshold. The room shell, street walls and cutaway
    // mask all sample the same section at the centre of each tile.
    internal readonly record struct House(int X, int Floor, int Span, int Eave, int Ridge,
        int Side, int Peak = 0, int Hip = 0)
    {
        internal double Roof(double x)
        {
            double run = Span * .5 - Hip - Math.Sign(x - Peak) * Peak;
            return Ridge - Math.Max(0, Math.Abs(x - Peak) - Hip) * (Ridge - Eave) / run;
        }
        internal static double Recede(double y, double t) => 2.7 + (y - 2.7) * (1 - .31 * t);
        internal int Ceiling(int dx) => (int)Math.Round(Roof(dx));
        internal Point Door => new(Center + X, Floor);
    }

    internal static bool Treehouse(int id) => id is >= Count and < Secret;
    internal static House Building(int id) => id switch
    {
        14 => new(-96, Ground, 39, 12, 20, 12, -3),
        15 => new(-33, Ground, 49, 15, 26, 15, Hip: 6),
        16 => new(86, Ground, 39, 12, 19, -13, 7),
        17 => new(-54, Deck, 39, 13, 25, 12, -4, 3),
        18 => new(54, Deck, 39, 13, 24, -12, Hip: 4),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    internal static Point Door(int id) => id == Secret ? new(Center + 46, Ground) : Building(id).Door;

    internal static Rectangle Interior(int id)
    {
        int width = id == Secret ? 63 : Building(id).Span + 10;
        int height = id == Secret ? 32 : Building(id).Ridge + 10;
        return new(4400 + (id - Count) * 210 - width / 2, 240 - height, width, height);
    }

    internal static Point Entry(int id) => new(Interior(id).Center.X - (id == Secret ? 16 : 0), 235);

    // Closed basins keep vanilla water out of the village and away from the star tide.
    private static readonly (int Left, int Right, int Depth)[] OriginalPools =
    [
        (4298, 4331, 9), (4350, 4395, 12), (4714, 4752, 10), (4771, 4802, 8)
    ];

    private static readonly (int Left, int Right, int Depth)[] ExtendedPools =
        [(4228, 4262, 6), .. OriginalPools, (4830, 4868, 6)];
    private static readonly (int Left, int Right, int Depth)[] ForestPools =
    [
        (6538, 6577, 6), (6608, 6664, 12), (6713, 6758, 8), (6788, 6850, 14), (6897, 6922, 5),
        (7279, 7321, 7), (7356, 7425, 14), (7453, 7485, 5), (7534, 7586, 11), (7630, 7663, 6)
    ];
    internal static (int Left, int Right, int Depth)[] Pools =>
        DeepForest ? ForestPools : HarborSystem.WideShore ? ExtendedPools : OriginalPools;

    internal static int Surface(int x)
    {
        if (Village(x))
            return Ground;
        int sea = Math.Max(ShoreLeft - x, x - ShoreRight + 1);
        if (sea > 0)
            return Ground + Math.Min(38, sea * 3 / 4);
        int edge = Math.Min(Math.Abs(x - Center) - Radius, 1 - sea);
        foreach (var (left, right, depth) in Pools)
        {
            if (x >= left && x <= right)
                return Ground + Math.Min(depth + 3, Math.Min(x - left, right - x));
            if (DeepForest)
                edge = Math.Min(edge, Math.Max(left - x, x - right));
        }
        if (DeepForest)
        {
            // Leave a level lip for reeds, then climb at most one tile per step.
            int hill = (int)(2.5 + 2.7 * Math.Sin(x * .129) + 1.7 * Math.Sin(x * .283));
            int rise = Math.Max(0, edge - 3) / 2;
            return Ground - Math.Clamp(hill, -rise, rise);
        }
        return Ground - Math.Min(edge / 3, (int)(3 + 1.6 * Math.Sin(x * .31) + 1.4 * Math.Sin(x * .17)));
    }

    private static void Platform(int x, int y, SlopeType slope = SlopeType.Solid)
    {
        Tile t = Main.tile[x, y];
        t.ResetToType(GetInstance<GrovePlatformTile>().Type);
        t.TileFrameX = t.TileFrameY = 0;
        t.Slope = slope;
    }

    // Background walls carry the same silhouette as the detailed client elevation.
    private readonly record struct Branch(double X, double Y, double Radius, double EndX, double EndY, double Tip);
    private static IEnumerable<Branch> Limbs(int side)
    {
        double root = side * 62;
        for (int i = -3; i <= 3; i++)
        {
            double x = root + i * 5, dx = i * 10;
            yield return new(x, 22, 9, x + dx * .39, 8, 5);
            yield return new(x + dx * .39, 8, 5, x + dx, 0, 1.7);
        }
        double trunk = side * 70;
        yield return new(root, 1, 18, trunk, 24, 14);
        yield return new(trunk, 24, 14, side * 79, 47, 12);
        yield return new(side * 79, 47, 12, side * 74, 69, 11);
        yield return new(side * 74, 69, 11, side * 84, 89, 9);
        yield return new(side * 84, 89, 9, side * 78, 120, 4);
        foreach (int sign in new[] { -1, 1 })
        {
            double x = side * 75, y = sign == side ? 50 : 69;
            yield return new(x, y, 8, x + sign * 23, y + 20, 6);
            yield return new(x + sign * 23, y + 20, 6, x + sign * 49, y + 28, 4);
            yield return new(x + sign * 49, y + 28, 4, x + sign * 64, y + 45, 1);
            yield return new(x + sign * 23, y + 20, 5, x + sign * 32, y + 46, 3);
            yield return new(x + sign * 32, y + 46, 3, x + sign * 21, y + 59, .7);
            yield return new(x + sign * 49, y + 28, 3, x + sign * 76, y + 22, .7);
        }
    }

    internal static readonly (int X, int Y, int Radius)[] Crowns =
    [
        (142, 86, 21), (112, 105, 24), (26, 111, 25), (65, 118, 26),
        (101, 127, 22), (60, 132, 21), (83, 97, 14), (127, 94, 13)
    ];

    private static IEnumerable<(Point Position, bool Leaf)> Tree(int side)
    {
        foreach (Branch limb in Limbs(side))
        {
            int n = (int)Math.Max(Math.Abs(limb.EndX - limb.X), Math.Abs(limb.EndY - limb.Y));
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n;
                int x = (int)Math.Round(limb.X + t * (limb.EndX - limb.X));
                int y = Ground - (int)Math.Round(limb.Y + t * (limb.EndY - limb.Y));
                int r = Math.Max(1, (int)(limb.Radius + t * (limb.Tip - limb.Radius)) - 1);
                for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r && y + dy < Ground; dy++)
                    if (dx * dx + dy * dy <= r * r)
                        yield return (new(x + dx, y + dy), false);
            }
        }
        foreach (var (x, y, r) in Crowns)
        for (int dx = -r; dx <= r; dx++)
        for (int dy = -r / 2; dy <= r / 2; dy++)
            if (dx * dx + dy * dy * 4 < r * r)
                yield return (new(x * side + dx, Ground - y + dy), true);
    }

    internal static int Root(int side, int i, int d) =>
        side * (int)(60 + (i - 4) * (4 + d * .27) + 5 * Math.Sin(i * 27 + d * .14)
            + 1.5 * Math.Sin(i + d * .44));

    private static ushort Front(House house, int dx, int h) =>
        h <= 2 ? GetInstance<GroveStoneWall>().Type :
        h >= house.Ceiling(dx) - 1 ? GetInstance<GroveMossWall>().Type : GetInstance<GrovePlankWall>().Type;

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        for (int x = West; x < East; x++)
        {
            int top = Surface(x);
            for (int y = top; y < Floor; y++)
            {
                int depth = y - top;
                Tile tile = Main.tile[x, y];
                tile.ResetToType(depth == 0 && Village(x) ? GetInstance<GroveRoadTile>().Type :
                    depth == 0 && top <= Water ? TileID.Grass :
                    depth < 9 ? TileID.Dirt : depth < 39 ? TileID.Mud : TileID.Stone);
                tile.TileColor = depth == 0 && top <= Water ? PaintID.None :
                    depth < 9 ? PaintID.BrownPaint : PaintID.BlackPaint;
            }
        }
        foreach (var (left, right, depth) in Pools)
        for (int x = left; x <= right; x++)
        {
            for (int y = Water; y < Surface(x); y++)
            {
                Tile t = Main.tile[x, y];
                t.LiquidType = LiquidID.Water;
                t.LiquidAmount = 255;
            }
            int span = x - left;
            if (span < 3 || x > right - 3)
                continue;
            // Short broken runs over the shallows, staggered footholds in deep water.
            int plank = Ground + 1;
            bool post;
            if (DeepForest)
            {
                int length = depth >= 10 ? 4 : 6, stride = length + 4 + depth % 3;
                int step = (span - 3) % stride;
                if (step >= length)
                    continue;
                plank -= ((span - 3) / stride + depth) % 3;
                post = step == 1;
            }
            else
            {
                if (span % 13 >= 11)
                    continue;
                post = span % 13 is 3 or 10;
            }
            Platform(x, plank);
            if (post)
                for (int y = plank + 1; y < Surface(x); y++)
                    Main.tile[x, y].WallType = GetInstance<GroveBarkWall>().Type;
        }
        for (int x = ShoreRight + 1; x <= Pier.X + 8; x++)
        {
            Main.tile[x, Ground].ResetToType(TileID.WoodBlock);
            if ((x - Pier.X) % 6 == 0)
                for (int y = Ground + 1; y < Surface(x); y++)
                    Main.tile[x, y].WallType = GetInstance<GroveBarkWall>().Type;
        }
        for (int dx = -Stair + Rise + 1; dx < Stair - Rise; dx++)
            Platform(Center + dx, Deck);
        foreach (int side in new[] { -1, 1 })
        {
            for (int j = 1; j <= Rise; j++)
                Platform(Center + side * (Stair - j), Ground - j,
                    side < 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft);
            // Forks reach into the subsoil, with finer lateral roots on either side.
            for (int i = 0; i < 9; i++)
            for (int d = 1; d <= 58; d++)
            {
                int x = Center + Root(side, i, d);
                int radius = (58 - d) / 15;
                for (int k = -radius; k <= radius; k++)
                {
                    Tile t = Main.tile[x + k, Ground + d];
                    t.ResetToType(TileID.LivingWood);
                    t.TileColor = k == -radius ? PaintID.BrownPaint : PaintID.BlackPaint;
                }
            }
        }
        foreach (var (position, wall) in Structure.Value)
            Main.tile[Center + position.X, position.Y].WallType = wall;
        for (int id = Count; id <= Secret; id++)
            BuildRoom(id);
        FurnishStreet();
    }

    // Cache X relative to the village so switching maps keeps the same walls. The cutaway needs
    // their profile when the multiplayer client has unloaded the street section.
    internal static readonly Lazy<Dictionary<Point, ushort>> Structure = new(() =>
    {
        Dictionary<Point, ushort> cells = new();
        ushort bark = GetInstance<GroveBarkWall>().Type, maple = GetInstance<GroveMapleWall>().Type;
        foreach (int side in new[] { -1, 1 })
            foreach (var (p, leaf) in Tree(side))
                cells[p] = leaf ? maple : bark;
        for (int id = Count; id < Secret; id++)
        {
            House house = Building(id);
            Point p = new(house.X, house.Floor);
            for (int dx = -house.Span / 2; dx <= house.Span / 2; dx++)
            for (int h = 1; h <= house.Ceiling(dx); h++)
                cells[new(p.X + dx, p.Y - h)] = Front(house, dx, h);
            for (int i = 1; i <= Math.Abs(house.Side); i++)
            for (int h = 2; h <= House.Recede(house.Eave, (double)i / Math.Abs(house.Side)) - 1; h++)
                cells[new(p.X + Math.Sign(house.Side) * (house.Span / 2 + i), p.Y - h)] = bark;
        }
        return cells;
    });
}
