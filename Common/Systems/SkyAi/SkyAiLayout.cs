using System;
using System.Collections.Generic;
using System.Linq;
using FracturedRefrain.Common.Subworlds;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Systems.SkyAi;

public enum SkyAiKind : byte { Neon, DeepSeek, Claude, ChatGPT }

public static class SkyAiLayout
{
    internal enum Part { Brick, Lamp, Core, Platform, Bezel, Marquee, Speaker, Deck, Trim, Button }
    internal readonly record struct Cell(Part Part, short X, short Y);
    internal static readonly SkyAiKind[] Kinds = Enum.GetValues<SkyAiKind>();
    private static readonly Point[] LegacyCenters = [new(520, 420), new(1080, 830), new(2120, 830), new(2680, 420)];
    private static readonly Point[] LowerCenters = [new(520, 870), new(1080, 1080), new(2120, 1080), new(2680, 870)];
    private static Point[] Defaults => FirmamentTerrain.SkyTop == 0 ? LegacyCenters : LowerCenters;
    private static readonly Dictionary<Point, Cell>[] Plans = Kinds.Select(Build).ToArray();
    internal static IReadOnlyDictionary<Point, Cell> Plan(SkyAiKind kind) => Plans[(int)kind];

    // Frozen v1 coordinates are the ownership test for migration, especially for vanilla platforms.
    private static readonly Dictionary<Point, Cell>[] LegacyPlans = Kinds.Select(BuildLegacy).ToArray();
    internal static IReadOnlyDictionary<Point, Cell> LegacyPlan(SkyAiKind kind) => LegacyPlans[(int)kind];

    public static Rectangle Building(Point c) => new(c.X - 80, c.Y - 48, 161, 97);
    public static Rectangle Protection(Point c) => new(c.X - 104, c.Y - 72, 209, 145);
    public static Rectangle Arena(Point c) => new(c.X - 88, c.Y - 56, 177, 113);
    public static Vector2 World(Point c, int u = 0, int v = 0) => new((c.X + u) * 16 + 8, (c.Y + v) * 16 + 8);

    internal static IEnumerable<Point> Candidates(SkyAiKind kind) =>
        from i in Enumerable.Range(-3, 7)
        from j in Enumerable.Range(-2, 5)
        orderby i * i + j * j, Math.Abs(j), j, i
        select Defaults[(int)kind] + new Point(64 * i, 64 * j);

    internal static bool Legal(Point c)
    {
        if (c.X < 168 || c.X >= Main.maxTilesX - 168 ||
            c.Y < FirmamentTerrain.SkyTop + 312 || c.Y > Math.Min(1178, Main.maxTilesY - 137))
            return false;
        Rectangle area = Protection(c);
        return (area.Right <= 1320 || area.Left > 1880) &&
            !area.Intersects(new Rectangle(Main.spawnTileX - 96, Main.spawnTileY - 96, 193, 193));
    }

    internal static bool Screen(Point p) => Math.Abs(p.X) <= 68 && Math.Abs(p.Y) <= 39;

    // The screen is inset into a stepped shell. Both side doors run clear through the casing.
    private static Part? Shell(SkyAiKind kind, int x, int y)
    {
        if (y <= -40)
        {
            if (x > (y switch { -48 => 68, -47 => 72, -46 => 75, -45 => 77, _ => 78 }))
                return null;
            if (y <= -47)
            {
                bool crest = kind switch
                {
                    SkyAiKind.Neon => x is <= 3 or >= 54 and <= 58 or >= 62 and <= 65,
                    SkyAiKind.DeepSeek => (x + (y + 48) * 3) % 18 < 9,
                    SkyAiKind.Claude => x < 34 && x % 12 < (y == -48 ? 4 : 8),
                    _ => x is >= 16 and <= 20 or >= 32 and <= 43 or >= 55 and <= 59
                };
                return crest ? Part.Brick : Part.Bezel;
            }
            if (y <= -43)
            {
                if (x <= 34) return Part.Marquee;
                if (x is >= 37 and <= 58) return Part.Speaker;
                if (x is 61 or 63 or 65) return Part.Brick;
            }
            if (y == -40 && x <= 69) return Part.Trim;
            if (y == -42 && x <= 34) return Part.Brick;
            return Part.Bezel;
        }
        if (y < 40)
        {
            if (x <= 68 || x > 78 || y is >= -13 and <= 18)
                return null;
            if (x == 69 || (y is -14 or 19) && x <= 74) return Part.Trim;
            if (x - 69 <= Math.Abs(y) - 36) return Part.Trim;
            if (x is >= 72 and <= 74 && (y is >= -34 and <= -18 or >= 23 and <= 34))
                return Part.Speaker;
            if (x == 76 || x >= 77 && y % 6 is 0 or 1) return Part.Brick;
            return Part.Bezel;
        }
        if (y == 40) return x <= 68 ? Part.Trim : Part.Deck;
        if (y <= 42) return x <= 5 ? Part.Brick : Part.Deck;
        if (y <= 46)
        {
            if (x > 79 - (y - 43)) return null;
            if (x <= 4 || x is 10 or 65) return Part.Brick;
            if (y != 46 && x is >= 15 and <= 38) return Part.Speaker;
            if (y != 46 && x is >= 44 and <= 60) return Part.Marquee;
            return Part.Bezel;
        }
        return x >= 46 && x <= 74 || y == 47 && x < 46 ? Part.Bezel : null;
    }

    private static Dictionary<Point, Cell> Build(SkyAiKind kind)
    {
        Dictionary<Point, Cell> cells = new();
        for (int x = -80; x <= 80; x++)
        for (int y = -48; y <= 48; y++)
            if (Shell(kind, Math.Abs(x), y) is Part part)
                cells.Add(new(x, y), new(part, 0, 0));

        void ObjectAt(Part part, int left, int top, int size)
        {
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                cells.Add(new(left + x, top + y), new(part, (short)(18 * x), (short)(18 * y)));
        }
        void Pair(Part part, int x, int y)
        {
            ObjectAt(part, x, y, 2);
            ObjectAt(part, -x - 1, y, 2);
        }
        void Rail(int left, int right, int y, bool mirror = false)
        {
            for (int x = left; x <= right; x++)
                cells.Add(new(x, y), new(Part.Platform, 0, 0));
            if (mirror)
                Rail(-right, -left, y);
        }

        ObjectAt(Part.Core, -1, 37, 3);
        Pair(Part.Button, 38, 38);
        Pair(Part.Button, 54, 38);
        // Keep every v2 lamp. Eight above, four per pillar outside the doors, eight between the controls.
        Pair(Part.Lamp, 65, -39);
        foreach (int y in new[] { -30, -20, 20, 29 })
            Pair(Part.Lamp, 65, y);
        foreach (int x in new[] { 9, 27, 46, 65 })
            Pair(Part.Lamp, x, 38);
        switch (kind)
        {
            case SkyAiKind.Neon:
                Pair(Part.Lamp, 10, -39);
                Pair(Part.Lamp, 32, -39);
                Pair(Part.Lamp, 49, -39);
                Rail(-18, 18, -13);
                Rail(28, 56, 4, true);
                Rail(-13, 13, 21);
                break;
            case SkyAiKind.DeepSeek:
                Pair(Part.Lamp, 9, -39);
                Pair(Part.Lamp, 28, -39);
                Pair(Part.Lamp, 48, -39);
                Rail(36, 58, -16, true);
                Rail(13, 33, 1, true);
                Rail(-22, 22, 20);
                break;
            case SkyAiKind.Claude:
                Pair(Part.Lamp, 8, -39);
                Pair(Part.Lamp, 24, -39);
                Pair(Part.Lamp, 44, -39);
                Rail(-56, -23, 15);
                Rail(-15, 15, 0);
                Rail(23, 56, -15);
                break;
            case SkyAiKind.ChatGPT:
                Pair(Part.Lamp, 7, -39);
                Pair(Part.Lamp, 20, -39);
                Pair(Part.Lamp, 40, -39);
                Rail(26, 54, -10, true);
                Rail(26, 54, 19, true);
                Rail(-12, 12, 5);
                break;
        }
        foreach ((Point p, Cell cell) in cells)
            if (!Building(default).Contains(p) ||
                Screen(p) && cell.Part is not (Part.Core or Part.Lamp or Part.Button or Part.Platform))
                throw new InvalidOperationException($"Invalid {kind} cabinet at {p}");
        return cells;
    }

    private static Dictionary<Point, Cell> BuildLegacy(SkyAiKind kind)
    {
        Dictionary<Point, Cell> cells = new();
        void Fill(int left, int right, int top, int bottom, Part part, bool mirror = false)
        {
            for (int x = left; x <= right; x++)
            for (int y = top; y <= bottom; y++)
            {
                Point p = new(x, y);
                Cell cell = part is Part.Lamp or Part.Core
                    ? new(part, (short)((x - left) * 18), (short)((y - top) * 18)) : new(part, 0, 0);
                if (!Building(default).Contains(p) || !cells.TryAdd(p, cell) && (part != Part.Brick || cells[p] != cell))
                    throw new InvalidOperationException($"Invalid {kind} blueprint at {p}");
            }
            if (mirror)
                Fill(-right, -left, top, bottom, part);
        }
        void S(int l, int r, int t, int b) => Fill(l, r, t, b, Part.Brick, true);
        void D(int x, int y) => Fill(x, x + 1, y, y + 1, Part.Lamp, true);
        void L(int l, int r, int y, bool mirror = false) => Fill(l, r, y, y, Part.Platform, mirror);

        Fill(-72, 72, 40, 42, Part.Brick);
        Fill(-52, 52, 43, 44, Part.Brick);
        Fill(-18, 18, 45, 48, Part.Brick);
        Fill(-1, 1, 37, 39, Part.Core);
        switch (kind)
        {
            case SkyAiKind.Neon:
                S(72, 76, 12, 42);
                S(68, 72, -42, -14);
                S(64, 76, -44, -42);
                S(69, 70, -48, -45);
                for (int i = 0; i < 4; i++)
                    S(74, 80, 16 + 5 * i, 17 + 5 * i);
                D(65, -41); D(73, 10); D(54, 38);
                L(28, 56, 14, true); L(-18, 18, -9);
                break;
            case SkyAiKind.DeepSeek:
                for (int i = 0; i < 5; i++)
                    S(56 + 5 * i, 60 + 5 * i, 36 - 4 * i, 39 - 4 * i);
                S(62, 65, -32, -16);
                S(66, 69, -40, -24);
                S(70, 73, -48, -32);
                D(62, 30); D(63, -34); D(71, -30);
                L(33, 54, -12, true); L(-24, 24, 20);
                break;
            case SkyAiKind.Claude:
                S(66, 70, 10, 39);
                S(66, 70, -36, -11);
                for (int i = 0; i < 4; i++)
                    S(56 - 10 * i, 70 - 10 * i, -39 - 3 * i, -36 - 3 * i);
                S(71, 80, 32, 36);
                D(67, 8); D(74, 30); D(44, 38);
                L(-55, -22, 14); L(-15, 15, 0); L(22, 55, -14);
                break;
            case SkyAiKind.ChatGPT:
                S(72, 76, 17, 39);
                S(72, 76, -43, -18);
                S(14, 80, -46, -43);
                S(32, 43, -48, -47);
                for (int x = 20; x <= 60; x += 20)
                    S(x, x + 1, -42, -37);
                D(20, -36); D(40, -36); D(60, -36); D(73, 15);
                L(26, 54, 19, true); L(26, 54, -9, true);
                break;
        }
        int[] bricks = [1535, 1401, 1893, 1929], platforms = [95, 93, 99, 116];
        int Count(Part part) => cells.Values.Count(cell => cell.Part == part);
        if (Count(Part.Brick) != bricks[(int)kind] || Count(Part.Platform) != platforms[(int)kind] ||
            Count(Part.Lamp) != (kind == SkyAiKind.ChatGPT ? 32 : 24) || Count(Part.Core) != 9)
            throw new InvalidOperationException($"Incorrect {kind} blueprint counts");
        return cells;
    }
}
