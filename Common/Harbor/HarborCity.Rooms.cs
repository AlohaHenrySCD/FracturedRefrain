using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Harbor;

internal static partial class HarborCity
{
    private static void Room(int id)
    {
        Rectangle bounds = Interior(id);
        Rectangle hall = bounds;
        hall.Inflate(-Shell, -Shell);
        Finish lining = id switch
        {
            0 or 5 or 8 => WallID.Planked,
            1 => new(WallID.WhiteDynasty, PaintID.PinkPaint),
            2 or 7 => WallID.BorealWood,
            3 or 11 => WallID.CogWall,
            4 => WallID.GreenStainedGlass,
            6 or 13 => WallID.BlueStarryGlassWall,
            9 => WallID.SmoothSandstone,
            10 => WallID.Sail,
            _ => Limestone
        };
        for (int x = bounds.Left; x < bounds.Right; x++)
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            if (!hall.Contains(x, y))
            {
                // Solid light-blocking tile backed with opaque wall, including the corners.
                Main.tile[x, y].ResetToType(TileID.MarbleBlock);
                Wall(x, y, Slate);
            }
            else
                Wall(x, y, lining);
        }

        int left = hall.Left, right = hall.Right - 1, top = hall.Top, floor = hall.Bottom, c = hall.Center.X;
        Finish beam = id is 3 or 11 ? Copper : id is 2 or 5 or 7 or 8 ? Timber : Brass;
        Panel(left, top, right, top + 1, beam);
        Panel(left, floor - 3, right, floor - 1, WallID.BorealWood);
        Panel(left, floor - 4, right, floor - 4, beam);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int dx = 9; dx < hall.Width / 2; dx += 14)
            {
                int x = c + dx * side;
                Panel(x - 1, top, x + 1, floor - 1, beam);
                Panel(x, top + 1, x, floor - 1, Limestone);
                for (int y = floor - 7; y > top + 2; y -= 12)
                {
                    Lantern(x, y);
                    if (dx + 9 < hall.Width / 2)
                        Window(x + 7 * side, y + 6, id is 4 or 6 ? Star : Amber);
                }
            }
        }
        int upper = floor - 12;
        if (id is 2 or 4 or 7 or 10 or 12)
        {
            Balcony(left, right, upper);
            Stairs(right - 14, floor, 1, 12);
            if (id is 2 or 7)
            {
                Balcony(left, right, upper - 12);
                Stairs(left + 14, upper, -1, 12);
            }
        }
        else
        {
            Balcony(right - 17, right, upper);
            Stairs(right - 16, floor, 1, 12);
        }

        Portico(Entry(id));
        Furnish(id, c, floor, top, right);
    }

    // Pass the floor and left edge. The vanilla object data supplies anchor,
    // style and frame offsets for the entire object, including alternate facings.
    private static void Furniture(int x, int floor, ushort type, int style = 0, int direction = -1)
    {
        TileObjectData data = TileObjectData.GetTileData(type, style);
        if (TileObject.CanPlace(x + data.Origin.X, floor - data.Height + data.Origin.Y, type, style, direction,
                out var placement))
            TileObject.Place(placement);
    }

    private static void Desk(int x, int y, ushort display)
    {
        Furniture(x - 1, y, TileID.Tables);
        Furniture(x - 1, y - 2, display);
        Furniture(x - 3, y, TileID.Chairs, direction: 1);
        Furniture(x + 3, y, TileID.Chairs);
    }

    private static void Furnish(int id, int x, int y, int ceiling, int right)
    {
        int upper = y - 12;
        Furniture(right - 4, upper, TileID.Lamps);
        Furniture(right - 14, upper, id switch
        {
            0 or 8 => TileID.Kegs,
            1 or 2 => TileID.CookingPots,
            3 or 11 => TileID.GrandfatherClocks,
            4 => TileID.PottedPlants1,
            10 => TileID.Loom,
            _ => TileID.Bookcases
        });
        switch (id)
        {
            case 0:
                // Salvaged portholes and a little fleet of bottles.
                for (int i = -1; i <= 1; i++)
                {
                    int cx = x + 11 * i;
                    Disc(cx, y - 18, 5, Brass);
                    Disc(cx, y - 18, 4, WallID.BlueStarryGlassWall);
                    Panel(cx - 3, y - 17, cx + 3, y - 17, Teal);
                    Wall(cx, y - 20, Star);
                }
                Desk(x - 10, y, TileID.ShipInABottle);
                Furniture(x + 11, y, TileID.SeaweedPlanter);
                Furniture(x + 15, y, TileID.Kegs);
                break;
            case 1:
                Awning(x, upper - 4, 14, Rose);
                Desk(x - 13, y, TileID.SliceOfCake);
                Desk(x - 4, y, TileID.TeaKettle);
                Desk(x + 12, y, TileID.SliceOfCake);
                Furniture(x + 19, y, TileID.Sinks);
                break;
            case 2:
                Furniture(x - 22, y, TileID.Fireplace);
                Furniture(x - 14, y, TileID.CookingPots);
                Desk(x - 4, y, TileID.Bowls);
                Desk(x + 15, y, TileID.Candles);
                for (int i = -2; i <= 2; i++)
                {
                    int bed = x + 12 * i;
                    Awning(bed, upper - 18, 5, Garnet);
                    Furniture(bed - 2, upper - 12, TileID.Beds);
                    Furniture(bed + 3, upper - 12, TileID.Lamps);
                    Furniture(bed - 1, upper, TileID.Benches);
                }
                break;
            case 3:
                Panel(x, ceiling + 8, x, y - 10, Gilt);
                Disc(x, y - 10, 3, Gilt);
                Dial(x, ceiling + 18, 14, true);
                Furniture(x - 15, y, TileID.GrandfatherClocks);
                Furniture(x - 10, y, TileID.WorkBenches);
                Furniture(x + 10, y, TileID.GrandfatherClocks);
                break;
            case 4:
                for (int i = -4; i <= 4; i++)
                {
                    int pot = x + 7 * i;
                    int h = 3 + (i * i + 3) % 7;
                    Panel(pot, ceiling + 2, pot, ceiling + h, WallID.LivingLeaf);
                    Disc(pot, ceiling + h + 1, 2, WallID.Flower);
                    if (i < 4)
                        Furniture(pot, upper, i % 2 == 0 ? TileID.PottedPlants1 : TileID.PottedPlants2);
                    if (i is < 0 and > -4 or 2 or 3)
                        Furniture(pot, y, TileID.ClayPot);
                }
                break;
            case 5:
                Swag(x - 23, x + 21, ceiling + 2);
                // A paper boat folded from a school exercise.
                for (int i = 0; i <= 6; i++)
                {
                    Panel(x - 10 + i, upper + i - 3, x + 10 - i, upper + i - 3, i < 3 ? Linen : SeaBlue);
                    Panel(x - i, upper + i - 10, x + i, upper + i - 10, Chalk);
                }
                Desk(x - 10, y, TileID.Books);
                Furniture(x + 10, y, TileID.Benches);
                break;
            case 6:
                Dial(x - 8, ceiling + 17, 13, false);
                // Telescope on a tripod aimed at the gap in the dome.
                for (int i = 0; i < 19; i++)
                {
                    int half = 1 + i / 8;
                    Panel(x + 5 + i, y - 13 - i - half, x + 5 + i, y - 13 - i + half,
                        i % 6 == 0 ? Gilt : Copper);
                }
                Stroke(x + 9, y - 16, x + 5, y - 1, Brass);
                Stroke(x + 9, y - 16, x + 14, y - 1, Brass);
                Desk(x - 13, y, TileID.Books);
                Furniture(x - 21, y, TileID.Bookcases);
                break;
            case 7:
                for (int shelf = x - 32; shelf <= x + 32; shelf += 4)
                {
                    Furniture(shelf, upper - 12, TileID.Bookcases);
                    if (Math.Abs(shelf - x) > 7)
                        Furniture(shelf, upper, TileID.Bookcases);
                }
                Desk(x - 14, y, TileID.Books);
                Desk(x + 14, y, TileID.Candles);
                Furniture(x + 23, y, TileID.Bookcases);
                break;
            case 8:
                for (int i = -20; i <= 20; i++)
                {
                    int keel = y - 12 - i * i / 46;
                    Panel(x + i, y - 21, x + i, keel, i % 5 == 0 ? Copper : Timber);
                    Wall(x + i, keel, Gilt);
                    if (i % 15 == 0)
                        Panel(x + i, ceiling, x + i, y - 21, Brass);
                }
                Furniture(x - 20, y, TileID.Sawmill);
                Furniture(x - 10, y, TileID.HeavyWorkBench);
                Desk(x + 14, y, TileID.ShipInABottle);
                break;
            case 9:
                Panel(x - 18, upper - 14, x + 13, upper, Brass);
                Panel(x - 17, upper - 13, x + 12, upper - 1, Teal);
                for (int i = 0; i <= 5; i++)
                {
                    int dot = upper - 7 + (int)(3 * Math.Sin(i * 1.5));
                    Disc(x - 15 + i * 5, dot, i % 3 == 0 ? 2 : 1, i == 5 ? Star : Linen);
                }
                Dial(x + 10, upper - 11, 5, false);
                Desk(x - 9, y, TileID.Books);
                Furniture(x + 10, y, TileID.Bookcases);
                break;
            case 10:
                for (int i = -3; i <= 3; i++)
                {
                    int roll = x + i * 7;
                    Finish cloth = ((i + 3) % 3) switch { 0 => Rose, 1 => Teal, _ => Linen };
                    Panel(roll - 2, ceiling + 3, roll + 2, upper - 8 + i % 3, cloth);
                    Wall(roll, upper - 7 + i % 3, Gilt);
                }
                Furniture(x - 15, y, TileID.Loom);
                Furniture(x - 9, y, TileID.DyeVat);
                Furniture(x + 11, y, TileID.Loom);
                break;
            case 11:
                for (int i = -2; i <= 2; i++)
                {
                    Disc(x + 6 * i, upper - 9 + i % 2 * 5, 5, Brass);
                    Disc(x + 6 * i, upper - 9 + i % 2 * 5, 4, Slate);
                    Disc(x + 6 * i, upper - 9 + i % 2 * 5, 2, i % 2 == 0 ? Amber : Star);
                }
                Furniture(x - 16, y, TileID.TinkerersWorkbench);
                Furniture(x - 9, y, TileID.Anvils);
                Furniture(x + 11, y, TileID.SteampunkBoiler);
                break;
            case 12:
                for (int i = -1; i <= 1; i++)
                {
                    int bay = x + 14 * i;
                    Panel(bay - 3, ceiling + 2, bay + 3, upper - 8, i == 0 ? Garnet : SeaBlue);
                    Disc(bay, upper - 13, 2, Gilt);
                    Furniture(bay, upper, TileID.Bookcases);
                }
                Desk(x - 7, y, TileID.Books);
                Desk(x + 13, y, TileID.Candles);
                Furniture(x - 21, y, TileID.GrandfatherClocks);
                break;
            case 13:
                Helm(x, ceiling + 16, 11);
                Desk(x - 9, y, TileID.ShipInABottle);
                Furniture(x + 10, y, TileID.GrandfatherClocks);
                Furniture(x + 14, y, TileID.Lamps);
                break;
        }
    }
}
