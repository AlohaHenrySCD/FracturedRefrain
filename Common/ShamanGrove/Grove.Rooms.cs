using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.ShamanGrove;

internal static partial class Grove
{
    private static void BuildRoom(int id)
    {
        Rectangle outer = Interior(id), hall = outer;
        hall.Inflate(-5, -5);
        int cx = hall.Center.X, floor = hall.Bottom;
        int exit = Entry(id).X;
        byte dye = id switch
        {
            14 => PaintID.GreenPaint, 15 => PaintID.DeepRedPaint, 16 => PaintID.OrangePaint,
            17 => PaintID.DeepPurplePaint, 18 => PaintID.DeepSkyBluePaint, _ => PaintID.DeepTealPaint
        };
        for (int x = outer.Left; x < outer.Right; x++)
        for (int y = outer.Top; y < outer.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            int d = Math.Abs(x - cx), h = floor - y, jamb = Math.Abs(x - exit);
            if (!hall.Contains(x, y) || Treehouse(id) && h > Building(id).Ceiling(x - cx))
            {
                tile.ResetToType(TileID.LivingWood);
                tile.WallType = WallID.GraniteBlock;
                continue;
            }
            bool beam = d % 9 == 0 || h < 3 || y == hall.Top + d / 5;
            tile.WallType = beam ? WallID.Wood : WallID.Planked;
            tile.WallColor = beam ? PaintID.BlackPaint : PaintID.BrownPaint;
            if (jamb <= 3 && h <= 8 - jamb / 2)
            {
                tile.WallType = WallID.BorealWood;
                tile.WallColor = jamb == 3 || h == 8 - jamb / 2 ? PaintID.OrangePaint : PaintID.None;
            }
            if (Treehouse(id) && d >= 9 && d <= 15 && h >= 6 && h <= 11)
            {
                tile.WallType = WallID.Glass;
                tile.WallColor = PaintID.DeepTealPaint;
                continue;
            }
            // Dyed pennants, hanging herbs and a ring of carved stones in the heartwood.
            if (id == Secret ? Math.Abs(d * d + (h - 11) * (h - 11) - 49) <= 8 :
                d % 9 is >= 3 and <= 6 && h >= 9 + d % 2 && y > hall.Top + 3)
            {
                tile.WallType = id switch { 14 => WallID.LivingLeaf, Secret => WallID.GraniteBlock, _ => WallID.Sail };
                tile.WallColor = h % 5 == 1 ? PaintID.YellowPaint : dye;
                tile.IsWallFullbright = true;
            }
        }

        void Place(int dx, ushort type, int direction = -1)
        {
            TileObjectData data = TileObjectData.GetTileData(type, 0);
            if (TileObject.CanPlace(cx + dx + data.Origin.X, floor - data.Height + data.Origin.Y,
                    type, 0, direction, out var placement))
                TileObject.Place(placement);
        }
        foreach (int side in new[] { -1, 1 })
        {
            int x = cx + side * (hall.Width / 2 - 2);
            WorldGen.PlaceTile(x, floor - 8, TileID.Torches, mute: true, style: id == Secret ? TorchID.Green : TorchID.Torch);
            WorldGen.PlaceTile(exit + side * 4, floor - 6, TileID.Torches, mute: true);
        }
        switch (id)
        {
            case 14:
                Place(-18, TileID.PottedPlants1);
                Place(-13, TileID.ClayPot);
                Place(-10, TileID.ClayPot);
                Place(8, TileID.CookingPots);
                Place(13, TileID.PottedPlants2);
                break;
            case 15:
                Place(-22, TileID.Bookcases);
                Place(-17, TileID.Chairs, 1);
                Place(-16, TileID.Tables);
                Place(-13, TileID.Tables);
                Place(-10, TileID.Chairs);
                Place(9, TileID.Benches);
                Place(14, TileID.Fireplace);
                Place(20, TileID.Bookcases);
                break;
            case 16:
                Place(-17, TileID.Sawmill);
                Place(-11, TileID.WorkBenches);
                Place(9, TileID.HeavyWorkBench);
                Place(15, TileID.Benches);
                break;
            case 17:
                Place(-17, TileID.LivingLoom);
                Place(-11, TileID.Loom);
                Place(9, TileID.DyeVat);
                Place(14, TileID.WorkBenches);
                break;
            case 18:
                Place(-17, TileID.Bookcases);
                Place(-11, TileID.CookingPots);
                Place(9, TileID.Tables);
                Place(14, TileID.PottedCrystalPlants);
                break;
            case Secret:
                Place(-24, TileID.PottedPlants2);
                Place(20, TileID.PottedPlants1);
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
