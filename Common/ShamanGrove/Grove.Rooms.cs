using System;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.Tiles.ShamanGrove;
using FracturedRefrain.Content.Walls.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using static Terraria.ModLoader.ModContent;

namespace FracturedRefrain.Common.ShamanGrove;

internal static partial class Grove
{
    private static void BuildRoom(int id)
    {
        Rectangle outer = Interior(id), hall = outer;
        hall.Inflate(-5, -5);
        int cx = hall.Center.X, floor = hall.Bottom;
        int exit = Entry(id).X;
        for (int x = outer.Left; x < outer.Right; x++)
        for (int y = outer.Top; y < outer.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            int d = Math.Abs(x - cx), h = floor - y, jamb = Math.Abs(x - exit);
            if (!hall.Contains(x, y) || Treehouse(id) && h > Building(id).Ceiling(x - cx))
            {
                tile.ResetToType(TileID.LivingWood);
                tile.WallType = GetInstance<GroveStoneWall>().Type;
                continue;
            }
            if (id == Secret)
            {
                bool ring = Math.Abs(d * d + (h - 11) * (h - 11) - 49) <= 8;
                tile.WallType = ring ? GetInstance<GroveGlassWall>().Type : GetInstance<GroveStoneWall>().Type;
            }
            else
            {
                tile.WallType = Front(Building(id), x - cx, h);
                if (d is 7 or 16 || h == Building(id).Eave && d < 16)
                    tile.WallType = GetInstance<GroveBarkWall>().Type;
                if (d is >= 9 and <= 15 && h is >= 6 and <= 11)
                    tile.WallType = GetInstance<GroveGlassWall>().Type;
            }
            if (jamb <= 3 && h <= 8 - jamb / 2)
            {
                bool frame = jamb == 3 || h == 8 - jamb / 2;
                tile.WallType = frame ? GetInstance<GrovePlankWall>().Type : GetInstance<GroveBarkWall>().Type;
                tile.WallColor = frame ? PaintID.OrangePaint : PaintID.None;
            }
        }

        void Place(int dx, int type, int direction = -1) =>
            Install(cx + dx, floor, type, direction);

        foreach (int side in new[] { -1, 1 })
        {
            Install(cx + side * (hall.Width / 2 - 2) - 1, floor - 6, TileType<GroveLanternTile>());
            Install(exit + side * 5 - 1, floor - 5, TileType<GroveLanternTile>());
            if (id != Secret)
                Install(cx + side * 7 - 1, floor - Math.Min(10, Building(id).Ceiling(side * 8) - 6),
                    TileType<GroveBannerTile>());
            else
                Place(side * 10 - 1, TileType<GroveTotemTile>());
        }
        if (id is 15 or 18)
            Install(cx - 2, floor - 12, TileType<GroveMaskTile>());
        switch (id)
        {
            case 14:
                Place(-18, TileType<GroveShelfTile>());
                Place(-13, TileType<GroveHerbsTile>());
                Place(-10, TileType<GroveFungusTile>());
                Place(8, TileID.CookingPots);
                Place(13, TileType<GroveShelfTile>());
                break;
            case 15:
                Place(-22, TileID.Bookcases);
                Place(-17, TileType<GroveChairTile>(), 1);
                Place(-16, TileType<GroveTableTile>());
                Place(-13, TileType<GroveTableTile>());
                Place(-10, TileType<GroveChairTile>());
                Place(9, TileType<GroveBenchTile>());
                Place(14, TileID.Fireplace);
                Place(20, TileID.Bookcases);
                break;
            case 16:
                Place(-17, TileID.Sawmill);
                Place(-12, TileID.WorkBenches);
                Place(4, TileType<GroveLogsTile>());
                Place(9, TileID.HeavyWorkBench);
                Place(15, TileType<GroveBenchTile>());
                break;
            case 17:
                Place(-17, TileID.LivingLoom);
                Place(-11, TileID.Loom);
                Place(9, TileID.DyeVat);
                Place(14, TileID.WorkBenches);
                Place(-7, TileType<GroveBenchTile>());
                break;
            case 18:
                Place(-17, TileID.Bookcases);
                Place(-11, TileID.CookingPots);
                Place(9, TileType<GroveTableTile>());
                Place(14, TileID.PottedCrystalPlants);
                Place(-7, TileType<GroveTotemTile>());
                break;
            case Secret:
                Place(-24, TileType<GroveStumpTile>());
                Place(20, TileType<GroveFungusTile>());
                for (int h = 1; h <= 2; h++)
                for (int dx = -5 + h; dx <= 5 - h; dx++)
                    Main.tile[cx + dx, floor - h].ResetToType(TileID.GraniteBlock);
                break;
        }
    }

    internal static bool Sanctuary(Point p) =>
        p.Y >= HarborMap.Ceiling && p.Y < HarborMap.Floor && Village(p.X) ||
        HarborRooms.RoomAt(p.X, p.Y) is >= HarborMap.Count and <= Secret || NeonRoom.Contains(p);
}
