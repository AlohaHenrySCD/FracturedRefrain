using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborCity
{
    // The index is the persistent address. The final two columns describe version 1 interiors.
    internal readonly record struct House(int OldX, int QuayX, int Rise, int Radius, int Floors, int Crown,
        int Gables, int Width, int Height)
    {
        public int X => HarborSystem.CompactQuay ? QuayX : OldX;
        public int Side => (Radius + 2) / 4;
        public bool SideOnRight => X < 3200;
        public int Eave => Ground - Rise - Floors * 12;
        public Rectangle Front => new(X - Radius + (SideOnRight ? 0 : Side), Eave,
            Radius * 2 + 1 - Side, Floors * 12);

        // The high end of each parapet faces uphill. The return is set back
        // from the street, leaving space for a courtyard on its neighbour.
        public int TerraceHeight(int dx)
        {
            int along = SideOnRight ? dx : -dx;
            return along >= Radius / 3 - X % 11 ? Crown : 2;
        }

        // Project parallel ridges a short distance toward the quay. The painted
        // roof and the destructible stair-step edge sample this same outline.
        public float RoofHeight(float column)
        {
            float half = Front.Width * .5f / Gables;
            float peak = SideOnRight ? half : Side + half;
            float height = 0;
            for (int i = 0; i < Gables; i++, peak += half * 2)
            {
                float dx = (column - peak) * (SideOnRight ? 1 : -1);
                float profile = dx < 0 ? 1 + dx / half :
                    dx < Side ? 1 - .09f * dx / Side : .91f * (1 - (dx - Side) / half);
                height = Math.Max(height, profile);
            }
            return height * Crown;
        }
    }

    private static readonly House[] Houses =
    [
        new(2842, 2962,   0, 21, 2,  8, 2,  79, 44), // 浅滩
        new(2890, 3010,   0, 25, 2, 11, 2,  85, 45), // 甜品
        new(2925, 2976,  36, 30, 4, 16, 3, 107, 57), // 旅店
        new(2975, 3030,  72, 17, 6, 23, 1,  81, 66), // 钟楼
        new(3022, 3034,  36, 27, 2, 18, 2,  95, 51), // 花房
        new(3070, 3089,   0, 17, 1,  5, 1,  75, 39), // 桥下
        new(3110, 3103, 108, 26, 3, 24, 2, 105, 63), // 天文台
        new(3280, 3274,  72, 30, 4, 21, 3, 115, 61), // 图书室
        new(3420, 3382,   0, 30, 2,  9, 3, 109, 50), // 船匠
        new(3336, 3319,  36, 22, 2, 11, 1,  91, 45), // 绘图
        new(3364, 3228,   0, 24, 2,  9, 2,  91, 48), // 织帆
        new(3448, 3363,  36, 21, 3, 13, 2,  93, 52), // 机械
        new(3392, 3232,  36, 30, 3, 20, 2, 109, 57), // 港务
        new(3490, 3271,   0, 17, 4, 19, 1,  85, 48), // 领航
    ];

    internal const int StoreyHeight = 12;
    // Only version 3 used the larger, centre-aligned halls.
    private readonly record struct Plan(int FrontLevels, int Parapet, int V3Width, int V3Levels);
    private static readonly Plan[] Plans =
    [
        new(1, 6, 65, 2), new(2, 4, 73, 2), new(2, 9, 91, 4), new(3, 4, 65, 4),
        new(2, 5, 77, 3), new(1, 7, 65, 2), new(2, 7, 85, 3), new(2, 9, 95, 4),
        new(2, 6, 97, 3), new(2, 3, 75, 2), new(1, 8, 81, 2), new(2, 6, 79, 3),
        new(2, 9, 91, 3), new(2, 4, 69, 3)
    ];

    internal static Point Berth => new(HarborSystem.CompactQuay ? PierEnd - 3 : 3562, Ground);
    internal static int Storeys(int id) => HarborSystem.ExpandedRooms ? Plans[id].V3Levels : Houses[id].Floors;
    internal static House Building(int id)
    {
        House house = Houses[id];
        if (!HarborSystem.Terraced)
            return house;
        // Close the single-tile seams between the two pairs of waterfront shops.
        return house with
        {
            Radius = house.Radius + (id is 0 or 10 ? 1 : 0),
            Floors = Plans[id].FrontLevels, Crown = Plans[id].Parapet
        };
    }
    internal static Point Door(int id) => new(Houses[id].X, Ground - Houses[id].Rise);

    // The street and the interior have independent silhouettes. Keep the
    // version 2 door offset even when the street return or parapet changes.
    internal static Rectangle Cutaway(int id)
    {
        if (HarborSystem.ExpandedRooms)
        {
            Point p = Door(id);
            int width = Plans[id].V3Width, height = Plans[id].V3Levels * 14;
            return new(p.X - width / 2, p.Y - height, width, height);
        }
        Rectangle front = Houses[id].Front;
        return new(front.X + 1, front.Y + 1, front.Width - 2, front.Height - 1);
    }

    internal static Rectangle Interior(int id)
    {
        House h = Houses[id];
        int center = 2330 + 290 * (id % 7), bottom = 180 + 230 * (id / 7);
        if (HarborSystem.LegacyRooms)
            return new(center - h.Width / 2, bottom - h.Height, h.Width, h.Height);
        Rectangle room = Cutaway(id);
        room.Inflate(Shell, Shell);
        return new(center - room.Width / 2, bottom - room.Height, room.Width, room.Height);
    }

    internal static int RoomAt(int x, int y, int margin = 0)
    {
        if (y >= 500 || x < 2200 || x >= 4200)
            return -1;
        for (int id = 0; id < Count; id++)
        {
            Rectangle room = Interior(id);
            room.Inflate(margin, margin);
            if (room.Contains(x, y))
                return id;
        }
        return -1;
    }

    private const int Shell = 5;

    // The inner four courses are mineable. Reveal them as soon as someone
    // opens a recess, before an occupant or an item can fall behind the mask.
    internal static Rectangle VisibleInterior(int id, Rectangle occupant)
    {
        Rectangle room = HarborRooms.Interior(id);
        Rectangle hall = room;
        hall.Inflate(-Shell, -Shell);
        Rectangle pixels = new(hall.X * 16, hall.Y * 16, hall.Width * 16, hall.Height * 16);
        if (HarborSystem.LegacyRooms || HarborSystem.Broken(id) || !pixels.Contains(occupant))
            return room;
        for (int x = hall.Left - 1; x <= hall.Right; x++)
            if (!WorldGen.SolidTile(x, hall.Top - 1) || !WorldGen.SolidTile(x, hall.Bottom))
                return room;
        for (int y = hall.Top; y < hall.Bottom; y++)
            if (!WorldGen.SolidTile(hall.Left - 1, y) || !WorldGen.SolidTile(hall.Right, y))
                return room;
        return hall;
    }

    internal static Point Entry(int id)
    {
        Rectangle room = Interior(id);
        int offset = HarborSystem.LegacyRooms ? 12 : Shell + Door(id).X - Cutaway(id).Left;
        return new(room.Left + offset, room.Bottom - Shell);
    }

    internal static Point Resident(int id)
    {
        Point p = Entry(id);
        return new(HarborSystem.LegacyRooms ? Interior(id).Center.X + 4 :
            p.X + (Houses[id].SideOnRight ? -6 : 6), p.Y);
    }

    private readonly Dictionary<Point, Finish> wallPlan;
    private readonly bool oldLamps;

    private HarborCity(Dictionary<Point, Finish> wallPlan = null, bool oldLamps = false)
    {
        this.wallPlan = wallPlan;
        this.oldLamps = oldLamps;
    }

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        HarborCity city = new();
        city.PaintCity();
        city.DressStreet();
    }

    // Replay the painter into a temporary plan. Commit only the final layer at
    // each address: a staircase can overwrite an arch, then a shop can cover both.
    internal static void RefreshFinishes(bool oldLamps)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Dictionary<Point, Finish> plan = new();
        new HarborCity(plan, oldLamps).PaintCity();
        foreach (var (p, finish) in plan)
        {
            Tile t = Main.tile[p.X, p.Y];
            if (finish.OldWall == WallID.None || t.WallType != finish.OldWall ||
                t.WallColor != finish.OldPaint || t.IsWallFullbright != finish.Lit || t.IsWallInvisible)
                continue;
            t.WallType = finish.Wall;
            t.WallColor = finish.Paint;
            Framing.WallFrame(p.X, p.Y);
        }
    }

    private void PaintCity(bool outsideOnly = false)
    {
        Streets();
        for (int id = 0; id < Count; id++)
        {
            Facade(id);
            // The original and expanded halls used different furnishing plans.
            if (!outsideOnly && (wallPlan == null || !(HarborSystem.LegacyRooms || HarborSystem.ExpandedRooms)))
                Room(id);
            foreach (var cell in Perimeter(id))
            {
                if (wallPlan == null)
                    cell.Place();
                else if (cell.Wall)
                    wallPlan[new Point(cell.X, cell.Y)] = new(cell.Type, Lit: cell.Type == WallID.GoldBrick);
            }
        }
    }

    private const short MarblePlatform = 29 * 18;

    // The street outline is hammerable background masonry with a walkable sill.
    // Indoors the outer course is solid. The other four courses and furnishings are left to the player.
    private readonly record struct Edge(int X, int Y, ushort Type, bool Wall = false)
    {
        internal bool Matches()
        {
            Tile t = Main.tile[X, Y];
            return Wall ? t.WallType == Type :
                t.HasTile && t.TileType == Type && !t.IsActuated && !t.IsHalfBlock && t.Slope == SlopeType.Solid &&
                (Type != TileID.Platforms || t.TileFrameY == MarblePlatform);
        }

        internal void Place()
        {
            Tile t = Main.tile[X, Y];
            if (Wall)
            {
                t.WallType = Type;
                t.WallColor = PaintID.None;
                t.IsWallFullbright = Type == WallID.GoldBrick;
                t.IsWallInvisible = false;
                return;
            }
            t.ClearTile();
            t.HasTile = true;
            t.TileType = Type;
            t.TileFrameX = 0;
            t.TileFrameY = Type == TileID.Platforms ? MarblePlatform : (short)0;
            t.TileColor = PaintID.None;
            t.IsTileFullbright = false;
            t.IsTileInvisible = false;
        }
    }

    internal static int Roof(int id, int dx)
    {
        House h = Building(id);
        if (HarborSystem.Terraced)
            return h.Eave - h.TerraceHeight(dx);
        if (!HarborSystem.LegacyRooms)
            return h.Eave - (int)MathF.Round(h.RoofHeight(dx + h.Radius + .5f));
        double t = Math.Abs(dx) / (double)h.Radius;
        double profile = id is 1 or 4 or 6 or 7 or 12 or 13 ? Math.Sqrt(1 - t * t) : 1 - t;
        return Door(id).Y - h.Floors * 12 - (int)Math.Round(profile * h.Crown);
    }

    private static IEnumerable<Edge> Perimeter(int id)
    {
        House h = Building(id);
        int ground = Door(id).Y;
        for (int dx = -h.Radius; dx <= h.Radius; dx++)
        {
            int x = h.X + dx;
            yield return new(x, ground, h.Rise == 0 ? TileID.MarbleBlock : TileID.Platforms);
            int bottom = Math.Abs(dx) == h.Radius ? ground - 1 :
                Math.Max(Roof(id, dx), Math.Max(Roof(id, dx - 1), Roof(id, dx + 1)));
            for (int y = Roof(id, dx); y <= bottom; y++)
                yield return new(x, y, y > h.Eave ? WallID.MarbleBlock :
                    HarborSystem.LegacyRooms ? WallID.GoldBrick : WallID.GraniteBlock, true);
        }

        Rectangle r = Interior(id);
        for (int x = r.Left; x < r.Right; x++)
        {
            yield return new(x, r.Top, TileID.MarbleBlock);
            yield return new(x, r.Bottom - 1, TileID.MarbleBlock);
        }
        for (int y = r.Top + 1; y < r.Bottom - 1; y++)
        {
            yield return new(r.Left, y, TileID.MarbleBlock);
            yield return new(r.Right - 1, y, TileID.MarbleBlock);
        }
    }

    internal static bool Intact(int id)
    {
        foreach (var cell in Perimeter(id))
            if (!cell.Matches())
                return false;
        return true;
    }

    internal static void Repair(int id)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        foreach (var cell in Perimeter(id))
        {
            if (cell.Matches())
                continue;

            // Never replace a piece of a multi-tile object, e.g. a player's chest.
            Tile old = Main.tile[cell.X, cell.Y];
            if (!cell.Wall && old.HasTile && old.TileType != TileID.Platforms && Main.tileFrameImportant[old.TileType])
                continue;

            cell.Place();
            if (cell.Wall)
                WorldGen.SquareWallFrame(cell.X, cell.Y);
            else
                WorldGen.SquareTileFrame(cell.X, cell.Y);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendTileSquare(-1, cell.X - 1, cell.Y - 1, 3, 3);
        }
    }
}
