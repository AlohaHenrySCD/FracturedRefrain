using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.SteelShudder;

internal static class SteelRooms
{
    internal const int First = 20, Last = 27, Height = 36, Shell = 5;
    private static readonly (int X, int Width)[] Plans =
        [(2092, 40), (2026, 52), (1958, 48), (1880, 42), (1812, 46), (1748, 48), (1682, 42), (1614, 40)];

    internal static bool Contains(int id) => id is >= First and <= Last;
    internal static Point Door(int id) => new(Plans[id - First].X, id == 22 ? SteelMap.Walkway : HarborMap.Ground);
    internal static Point Entry(int id) => new(288 + 244 * (id - First), 235);
    internal static Rectangle Hall(int id)
    {
        Point p = Entry(id);
        int width = Plans[id - First].Width;
        return new(p.X - width / 2, p.Y - Height, width, Height);
    }

    internal static Rectangle Interior(int id)
    {
        Rectangle room = Hall(id);
        room.Inflate(Shell, Shell);
        return room;
    }

    internal static int RoomAt(int x, int y, int margin = 0)
    {
        if (y < 194 - margin || y >= 240 + margin)
            return -1;
        for (int id = First; id <= Last; id++)
        {
            Rectangle room = Interior(id);
            room.Inflate(margin, margin);
            if (room.Contains(x, y))
                return id;
        }
        return -1;
    }

    internal static void Generate()
    {
        for (int id = First; id <= Last; id++)
        {
            Rectangle outer = Interior(id), hall = Hall(id);
            int cx = hall.Center.X;
            for (int x = outer.Left; x < outer.Right; x++)
            for (int y = outer.Top; y < outer.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (!hall.Contains(x, y))
                {
                    tile.ResetToType(TileID.GrayBrick);
                    tile.WallType = WallID.GraniteBlock;
                }
                else
                    tile.WallType = y < hall.Bottom - 12 ? WallID.Glass : WallID.MarbleBlock;
            }

            void Place(int dx, ushort type, int direction = -1)
            {
                TileObjectData data = TileObjectData.GetTileData(type, 0);
                if (TileObject.CanPlace(cx + dx + data.Origin.X, hall.Bottom - data.Height + data.Origin.Y,
                    type, 0, direction, out var placement))
                    TileObject.Place(placement);
            }
            Place(-hall.Width / 2 + 1, TileID.PottedPlants1);
            Place(hall.Width / 2 - 4, TileID.PottedPlants2);
            Place(-13, id switch
            {
                21 => TileID.Loom, 22 => TileID.Bookcases, 23 => TileID.AmmoBox,
                24 => TileID.HeavyWorkBench, 27 => TileID.CookingPots, _ => TileID.Benches
            });
            if (id is 26 or 27)
            {
                Place(7, TileID.Chairs, 1);
                Place(8, TileID.Tables);
                Place(11, TileID.Chairs);
            }
            else
                Place(9, id is 20 or 25 ? TileID.Benches : TileID.WorkBenches);
        }
    }
}
