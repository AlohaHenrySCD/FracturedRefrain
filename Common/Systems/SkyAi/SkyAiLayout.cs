using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Systems.SkyAi;

public enum SkyAiKind : byte { Neon, DeepSeek, Claude, ChatGPT }

public static class SkyAiLayout
{
    internal enum Part { Brick, Lamp, Core, Platform }
    internal readonly record struct Cell(Part Part, short X, short Y);
    internal static readonly SkyAiKind[] Kinds = Enum.GetValues<SkyAiKind>();
    private static readonly Point[] Defaults = [new(520, 420), new(1080, 830), new(2120, 830), new(2680, 420)];
    private static readonly Dictionary<Point, Cell>[] Plans = Kinds.Select(Build).ToArray();
    internal static IReadOnlyDictionary<Point, Cell> Plan(SkyAiKind kind) => Plans[(int)kind];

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
        if (c.X < 168 || c.X >= Main.maxTilesX - 168 || c.Y < 312 || c.Y > Math.Min(1178, Main.maxTilesY - 137))
            return false;
        Rectangle area = Protection(c);
        return (area.Right <= 1320 || area.Left > 1880) &&
            !area.Intersects(new Rectangle(Main.spawnTileX - 96, Main.spawnTileY - 96, 193, 193));
    }

    private static Dictionary<Point, Cell> Build(SkyAiKind kind)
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
