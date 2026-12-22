using System;
using System.Collections.Generic;
using System.Linq;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Content.Tiles.SkyAi.GlitchKing;
using FracturedRefrain.Content.Walls.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Cell = FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout.Cell;
using Part = FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout.Part;

namespace FracturedRefrain.Common.Systems.SkyAi.GlitchKing;

public static class GlitchAltarLayout
{
    public static Point DefaultCenter => new(2990, FirmamentTerrain.SkyTop + 260);
    private static int MinCenterY => FirmamentTerrain.SkyTop + 241;
    private static int MaxCenterY => FirmamentTerrain.SkyTop + 540;
    public static Rectangle Building(Point c) => new(c.X - 110, c.Y - 60, 221, 121);
    public static Rectangle Protection(Point c) => new(c.X - 122, c.Y - 70, 245, 141);
    public static Rectangle Arena(Point c) => new(c.X - 118, c.Y - 68, 237, 137);
    internal static readonly IReadOnlyDictionary<Point, Cell> Plan = Build();
    internal static ushort ScreenType => (ushort)ModContent.WallType<GlitchScreenWall>();
    internal static bool Screen(Point p) => Math.Abs(p.X) <= 98 && Math.Abs(p.Y) <= 50;

    // Keep P east of the default ChatGPT site, below the satellite line and 64 tiles from the edge.
    internal static bool Legal(Point c) => c.X is >= 2907 and <= 3013 && c.Y >= MinCenterY && c.Y <= MaxCenterY;
    internal static IEnumerable<Point> Candidates() =>
        from dx in Enumerable.Range(-10, 13)
        from dy in Enumerable.Range(-2, 38)
        let c = DefaultCenter + new Point(dx * 8, dy * 8)
        where Legal(c)
        orderby dx * dx + dy * dy, Math.Abs(dy), dy, dx
        select c;

    internal static ushort TypeFor(Part part) => part switch
    {
        Part.Core => (ushort)ModContent.TileType<GlitchAltarTile>(),
        Part.Lamp => (ushort)ModContent.TileType<GlitchLampTile>(),
        Part.Brick => (ushort)ModContent.TileType<GlitchBrickTile>(),
        _ => SkyAiStructureTile.TypeFor(SkyAiKind.Neon, part) // Shared arcade tiles.
    };

    // Offset the two raster edges independently, without letting a tear reach either doorway.
    private static Part? Frame(int u, int y)
    {
        int x = Math.Abs(u);
        int shift = ((y + 60) / 3 + (u < 0 ? 3 : 0)) % 7;
        if (y < -50)
        {
            if (x > Math.Min(110, 94 + (y + 60) * 4)) return null;
            if (y == -51 && x <= 99) return Part.Trim;
            if (y is >= -57 and <= -53)
            {
                if (x <= 51) return Part.Marquee;
                if (x is >= 57 and <= 88) return Part.Speaker;
            }
            return (x + shift * 4) % 23 < 6 || y == -52 ? Part.Brick : Part.Bezel;
        }
        if (y <= 50)
        {
            if (x <= 98 || y is >= -17 and <= 18 || x > 110 - shift % 3) return null;
            if (x == 99 || (y is -18 or 19 && x <= 105)) return Part.Trim;
            if (x is >= 102 and <= 104 && Math.Abs(y) is >= 24 and <= 44) return Part.Speaker;
            return x == 106 - shift % 2 || (x + shift) % 6 < 2 ? Part.Brick : Part.Bezel;
        }
        if (x > 110 - Math.Max(0, y - 54) * 2) return null;
        if (y == 51) return x <= 12 ? Part.Brick : Part.Trim;
        if (y <= 54) return x <= 8 || x is 56 or 94 ? Part.Brick : Part.Deck;
        if (y <= 58 && x is >= 18 and <= 49) return Part.Speaker;
        if (y <= 58 && x is >= 61 and <= 90) return Part.Marquee;
        return x <= 5 || (x + shift) % 17 < 4 ? Part.Brick : Part.Bezel;
    }

    private static Dictionary<Point, Cell> Build()
    {
        Dictionary<Point, Cell> cells = new();
        for (int x = -110; x <= 110; x++)
        for (int y = -60; y <= 60; y++)
            if (Frame(x, y) is Part part)
                cells.Add(new(x, y), new(part, 0, 0));

        void Place(Part part, int left, int top, int width = 2, int height = 2)
        {
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                cells.Add(new(left + x, top + y), new(part, (short)(18 * x), (short)(18 * y)));
        }
        void Pair(Part part, int x, int y)
        {
            Place(part, x, y);
            Place(part, -x - 1, y);
        }
        void Rail(int left, int right, int y)
        {
            for (int x = left; x <= right; x++)
                cells.Add(new(x, y), new(Part.Platform, (short)(x == left ? 36 : x == right ? 18 : 0), 0));
        }

        Place(Part.Core, -2, 48, 5, 3);
        foreach (int x in new[] { 22, 42, 72 })
            Pair(Part.Button, x, 49);
        foreach (int x in new[] { 11, 32, 53, 74, 95 })
        {
            Pair(Part.Lamp, x, -50);
            Pair(Part.Lamp, x, 49);
        }
        foreach (int y in new[] { -37, -23, 22, 36 })
            Pair(Part.Lamp, 95, y);

        Rail(-66, -25, -33); Rail(25, 66, -33);
        Rail(-85, -58, -16); Rail(-22, 22, -16); Rail(58, 85, -16);
        Rail(-57, -13, 1); Rail(13, 57, 1);
        Rail(-84, -47, 18); Rail(-19, 19, 18); Rail(47, 84, 18);
        Rail(-61, -17, 35); Rail(17, 61, 35);
        return cells;
    }

    internal static bool Intact(Point c)
    {
        for (int x = -2; x <= 2; x++)
        for (int y = 48; y <= 50; y++)
        {
            Tile t = Main.tile[c.X + x, c.Y + y];
            if (!t.HasTile || t.IsActuated || t.TileType != TypeFor(Part.Core) ||
                t.TileFrameX != (x + 2) * 18 || t.TileFrameY != (y - 48) * 18)
                return false;
        }
        return true;
    }

    internal static bool Separated(Point c)
    {
        Rectangle area = Protection(c);
        foreach (SkyAiKind kind in SkyAiLayout.Kinds)
            if (SkyAiWorldSystem.TryGetCenter(kind, out Point other) && area.Intersects(SkyAiLayout.Protection(other)))
                return false;
        return !area.Intersects(new Rectangle(Main.spawnTileX - 96, Main.spawnTileY - 96, 193, 193));
    }

    // Orphaned pieces are evidence of a previous build. Never create a second altar beside them.
    internal static bool FindTraces(out Point center)
    {
        center = default;
        bool traces = false;
        int cores = 0;
        ushort core = TypeFor(Part.Core), lamp = TypeFor(Part.Lamp), brick = TypeFor(Part.Brick), wall = ScreenType;
        for (int x = 2907 - 110; x <= 3013 + 110; x++)
        for (int y = MinCenterY - 60; y <= MaxCenterY + 60; y++)
        {
            Tile t = Main.tile[x, y];
            traces |= t.WallType == wall || t.HasTile && (t.TileType == core || t.TileType == lamp || t.TileType == brick);
            if (t.HasTile && t.TileType == core && t.TileFrameX == 36 && t.TileFrameY == 18)
            {
                cores++;
                center = new(x, y - 49);
            }
        }
        if (cores != 1 || !Legal(center) || !Separated(center) || !Intact(center) || !Fingerprint(center))
            center = default;
        return traces;
    }

    private static bool Fingerprint(Point c)
    {
        foreach ((Point p, Cell cell) in Plan)
        {
            if (cell.Part != Part.Brick)
                continue;
            Tile t = Main.tile[c.X + p.X, c.Y + p.Y];
            if (!t.HasTile || t.TileType != TypeFor(Part.Brick) || t.TileFrameX != 0 || t.TileFrameY != 0)
                return false;
        }
        return true;
    }

    private static bool Vacant(Rectangle area)
    {
        Rectangle pixels = new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
        foreach (Player p in Main.ActivePlayers)
            if (pixels.Intersects(p.Hitbox))
                return false;
        foreach (Chest chest in Main.chest)
            if (chest != null && area.Intersects(new Rectangle(chest.x, chest.y, 2, 2)))
                return false;
        foreach (Sign sign in Main.sign)
            if (sign != null && area.Intersects(new Rectangle(sign.x, sign.y, 2, 2)))
                return false;
        foreach (Point16 p in TileEntity.ByPosition.Keys)
        {
            if (!WorldGen.InWorld(p.X, p.Y))
                continue;
            TileObjectData data = TileObjectData.GetTileData(Main.tile[p.X, p.Y]);
            if (area.Intersects(new Rectangle(p.X, p.Y, data?.Width ?? 3, data?.Height ?? 3)))
                return false;
        }
        for (int x = area.Left; x < area.Right; x++)
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Tile t = Main.tile[x, y];
            if (t.HasTile || t.WallType != WallID.None || t.LiquidAmount != 0 || t.HasActuator || t.IsActuated ||
                t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.TileColor != PaintID.None || t.WallColor != PaintID.None ||
                t.IsTileInvisible || t.IsWallInvisible || t.IsTileFullbright || t.IsWallFullbright || t.IsHalfBlock || t.Slope != 0)
                return false;
        }
        return true;
    }

    private readonly record struct Snapshot(TileTypeData Type, WallTypeData Wall, TileWallWireStateData State,
        LiquidData Liquid, TileWallBrightnessInvisibilityData Coatings)
    {
        public Snapshot(Tile t) : this(t.Get<TileTypeData>(), t.Get<WallTypeData>(), t.Get<TileWallWireStateData>(),
            t.Get<LiquidData>(), t.Get<TileWallBrightnessInvisibilityData>()) { }

        public void Restore(Tile t)
        {
            t.Get<TileTypeData>() = Type;
            t.Get<WallTypeData>() = Wall;
            t.Get<TileWallWireStateData>() = State;
            t.Get<LiquidData>() = Liquid;
            t.Get<TileWallBrightnessInvisibilityData>() = Coatings;
        }
    }

    internal static bool TryBuild(Point c)
    {
        if (!Legal(c) || !Separated(c) || !Vacant(Protection(c)))
            return false;
        Rectangle b = Building(c);
        Snapshot[,] old = new Snapshot[b.Width, b.Height];
        for (int x = 0; x < b.Width; x++)
        for (int y = 0; y < b.Height; y++)
            old[x, y] = new(Main.tile[b.X + x, b.Y + y]);

        try
        {
            // No placement/framing calls with side effects beyond B.
            for (int x = b.Left; x < b.Right; x++)
            for (int y = b.Top; y < b.Bottom; y++)
            {
                Point p = new(x - c.X, y - c.Y);
                Tile t = Main.tile[x, y];
                if (Plan.TryGetValue(p, out Cell cell))
                {
                    t.ResetToType(TypeFor(cell.Part));
                    t.TileFrameX = cell.X;
                    t.TileFrameY = cell.Y;
                    t.IsTileFullbright = true;
                }
                else if (!Screen(p))
                    continue;
                t.WallType = Screen(p) ? ScreenType : ArcadeWall.CasingType;
                t.IsWallFullbright = true;
            }
            for (int x = b.Left; x < b.Right; x++)
            for (int y = b.Top; y < b.Bottom; y++)
            {
                Point p = new(x - c.X, y - c.Y);
                Tile t = Main.tile[x, y];
                bool place = Plan.TryGetValue(p, out Cell cell);
                if (!place && !Screen(p))
                {
                    if (old[x - b.X, y - b.Y] != new Snapshot(t))
                        throw new InvalidOperationException($"Unexpected change at {p}");
                    continue;
                }
                Framing.WallFrame(x, y);
                if (t.WallType != (Screen(p) ? ScreenType : ArcadeWall.CasingType) || !t.IsWallFullbright ||
                    t.HasTile != place || t.IsTileFullbright != place || place && (t.TileType != TypeFor(cell.Part) ||
                    t.TileFrameX != cell.X || t.TileFrameY != cell.Y))
                    throw new InvalidOperationException($"Invalid altar cell at {p}");
            }
            return true;
        }
        catch (Exception ex)
        {
            for (int x = 0; x < b.Width; x++)
            for (int y = 0; y < b.Height; y++)
                old[x, y].Restore(Main.tile[b.X + x, b.Y + y]);
            ModContent.GetInstance<GlitchAltarSystem>().Mod.Logger.Warn($"Rolled back glitch altar at {c}", ex);
            return false;
        }
    }
}
