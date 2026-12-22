using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.Harbor;

internal static partial class HarborCity
{
    // The index is the persistent address. The two dimensions on the right include the light baffle.
    private readonly record struct House(int X, int Rise, int Radius, int Floors, int Crown, int Width, int Height);

    private static readonly House[] Houses =
    [
        new(2842,   0, 21, 2,  8,  79, 44), // 浅滩
        new(2890,   0, 25, 2, 11,  85, 45), // 甜品
        new(2925,  36, 30, 4, 16, 107, 57), // 旅店
        new(2975,  72, 17, 6, 23,  81, 66), // 钟楼
        new(3022,  36, 27, 2, 18,  95, 51), // 花房
        new(3070,   0, 17, 1,  5,  75, 39), // 桥下
        new(3110, 108, 26, 3, 24, 105, 63), // 天文台
        new(3280,  72, 30, 4, 21, 115, 61), // 图书室
        new(3420,   0, 30, 2,  9, 109, 50), // 船匠
        new(3336,  36, 22, 2, 11,  91, 45), // 绘图
        new(3364,   0, 24, 2,  9,  91, 48), // 织帆
        new(3448,  36, 21, 3, 13,  93, 52), // 机械
        new(3392,  36, 30, 3, 20, 109, 57), // 港务
        new(3490,   0, 17, 4, 19,  85, 48), // 领航
    ];

    internal static Point Berth => new(3562, Ground);
    internal static Point Door(int id) => new(Houses[id].X, Ground - Houses[id].Rise);

    internal static Rectangle Interior(int id)
    {
        House h = Houses[id];
        return new(2330 + 290 * (id % 7) - h.Width / 2, 180 + 230 * (id / 7) - h.Height, h.Width, h.Height);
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
    internal static Point Entry(int id) => new(Interior(id).Left + 12, Interior(id).Bottom - Shell);
    internal static Point Resident(int id) => new(Interior(id).Center.X + 4, Entry(id).Y);

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Streets();
        for (int id = 0; id < Count; id++)
        {
            Facade(id);
            Room(id);
            foreach (var cell in Perimeter(id))
                cell.Place();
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

    private static int Roof(int id, int dx)
    {
        House h = Houses[id];
        double t = Math.Abs(dx) / (double)h.Radius;
        double profile = id is 1 or 4 or 6 or 7 or 12 or 13 ? Math.Sqrt(1 - t * t) : 1 - t;
        return Door(id).Y - h.Floors * 12 - (int)Math.Round(profile * h.Crown);
    }

    private static IEnumerable<Edge> Perimeter(int id)
    {
        House h = Houses[id];
        int ground = Door(id).Y;
        for (int dx = -h.Radius; dx <= h.Radius; dx++)
        {
            int x = h.X + dx;
            yield return new(x, ground, h.Rise == 0 ? TileID.MarbleBlock : TileID.Platforms);
            // Fill the vertical steps between columns so a steep dome has no diagonal gaps.
            int shoulder = dx + (dx < 0 ? -1 : 1);
            int bottom = Math.Abs(dx) == h.Radius ? ground - 1 : Roof(id, shoulder);
            for (int y = Roof(id, dx); y <= bottom; y++)
                yield return new(x, y, y <= ground - h.Floors * 12 ? WallID.GoldBrick : WallID.MarbleBlock, true);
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
