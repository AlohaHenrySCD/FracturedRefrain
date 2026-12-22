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
                Main.tile[x, y].ResetToType(TileID.MarbleBlock);
                Wall(x, y, Slate);
            }
            else
                Wall(x, y, lining);
        }

        House house = Houses[id];
        int left = hall.Left, right = hall.Right - 1;
        Finish beam = id is 3 or 11 ? Copper : id is 2 or 5 or 7 or 8 ? Timber : Brass;
        Finish trim = id switch { 1 => Rose, 2 or 7 => Garnet, 4 or 9 or 10 => Teal, _ => Slate };
        for (int level = 0; level < house.Floors; level++)
        {
            int floor = hall.Bottom - level * 12;
            Panel(left, floor - 11, right, floor - 11, beam);
            Panel(left, floor - 3, right, floor - 1, WallID.BorealWood);
            Panel(left, floor - 4, right, floor - 4, trim);
            for (int side = -1; side <= 1; side += 2)
            {
                int post = side < 0 ? left + 1 : right - 1;
                Panel(post, floor - 10, post, floor - 1, beam);
                Stroke(post, floor - 7, post - side * 3, floor - 10, beam);
                Wall(post, floor - 7, Amber);
                Sconce(post, floor - 7);
            }
            if (level > 0)
            {
                for (int x = left; x <= right; x++)
                    Platform(x, floor);
                Panel(left, floor, right, floor, beam);
            }
        }

        // Leave three tiles beside the door and two for the landing. In the narrow
        // towers a straight flight only fits if it starts at the wall and rises over the door.
        Point door = Entry(id);
        int run = house.SideOnRight ? right - door.X : door.X - left;
        int wing = house.SideOnRight ? 1 : -1;
        for (int level = 1; level < house.Floors; level++, wing = -wing)
        {
            int edge = wing > 0 ? right : left;
            int floor = hall.Bottom - (level - 1) * 12;
            if (run < 3 + 12 + 2)
                Stairs(edge - 2 * wing, floor, -wing, 12);
            else
                Stairs(edge - 14 * wing, floor, wing, 12);
        }

        Furnish(id, hall);
        Portico(door);

        // Side sconces alone leave the centre of a wide loft in shadow.
        for (int level = 1; level < house.Floors; level++)
        {
            int height = hall.Bottom - level * 12 - 9;
            if (hall.Width >= 40)
            {
                Sconce(left + 14, height);
                Sconce(right - 14, height);
            }
            else
                Sconce(hall.Center.X, height);
        }
    }

    private static void Porthole(int x, int y, int radius)
    {
        Disc(x, y, radius, Brass);
        Disc(x, y, radius - 1, WallID.BlueStarryGlassWall);
        Panel(x - radius + 2, y + 1, x + radius - 2, y + 1, Teal);
        Wall(x - 1, y - 1, Star);
    }

    // All offsets are measured from the left edge of the clear room. Level zero
    // is the street, with twelve tiles between successive platform surfaces.
    private static void Furnish(int id, Rectangle hall)
    {
        int left = hall.Left, c = hall.Center.X, y = hall.Bottom, up = y - 12;
        void Place(int offset, int level, ushort type, int lift = 0, int direction = -1)
        {
            TileObjectData data = TileObjectData.GetTileData(type, 0);
            int x = left + offset, top = y - level * 12 - lift - data.Height;
            if (hall.Contains(new Rectangle(x, top, data.Width, data.Height)) &&
                TileObject.CanPlace(x + data.Origin.X, top + data.Origin.Y, type, 0, direction, out var placement))
                TileObject.Place(placement);
        }

        void Desk(int offset, int level, ushort display)
        {
            Place(offset - 1, level, TileID.Tables);
            Place(offset - 1, level, display, lift: 2);
            Place(offset - 3, level, TileID.Chairs, direction: 1);
            Place(offset + 3, level, TileID.Chairs);
        }

        switch (id)
        {
            case 0: // Salvage counter and a loft looking out through old portholes.
                Porthole(left + 7, y - 7, 3);
                for (int i = 0; i < 3; i++)
                    Porthole(left + 7 + i * 11, up - 6, i == 1 ? 4 : 3);
                Place(1, 0, TileID.SeaweedPlanter);
                Desk(7, 0, TileID.ShipInABottle);
                Place(12, 0, TileID.Lamps);
                Place(25, 0, TileID.Kegs);
                Place(28, 0, TileID.Kegs);
                Place(3, 1, TileID.WorkBenches);
                Place(8, 1, TileID.Kegs);
                Desk(15, 1, TileID.FishBowl);
                Place(25, 1, TileID.SeaweedPlanter);
                Place(30, 1, TileID.Benches);
                break;
            case 1: // Cake shop, with a striped tea terrace.
                Window(left + 8, y, Amber);
                Awning(left + 10, up - 6, 8, Rose);
                Awning(left + 30, up - 6, 8, Rose);
                Lantern(left + 20, up - 7);
                Place(1, 0, TileID.Sinks);
                Desk(8, 0, TileID.SliceOfCake);
                Place(13, 0, TileID.CookingPots);
                Place(16, 0, TileID.Lamps);
                Place(36, 0, TileID.Benches);
                Desk(8, 1, TileID.TeaKettle);
                Desk(20, 1, TileID.SliceOfCake);
                Desk(31, 1, TileID.TeaKettle);
                Place(36, 1, TileID.Pianos);
                break;
            case 2: // Hearth, dining room, guest rooms and an attic bath.
                Panel(left + 2, y - 10, left + 4, y - 3, Slate);
                Panel(left + 1, y - 3, left + 5, y - 3, Brass);
                Place(2, 0, TileID.Fireplace);
                Place(7, 0, TileID.Benches);
                Desk(15, 0, TileID.Bowls);
                Place(20, 0, TileID.Lamps);
                Place(44, 0, TileID.GrandfatherClocks);
                Window(left + 24, up, Amber);
                Window(left + 36, up, Amber);
                Lantern(left + 30, up - 7);
                Place(4, 1, TileID.CookingPots);
                Place(16, 1, TileID.Sinks);
                Desk(23, 1, TileID.TeaKettle);
                Desk(35, 1, TileID.Bowls);
                Place(42, 1, TileID.Pianos);
                for (int level = 2; level <= 3; level++)
                {
                    for (int bay = 0; bay < 2; bay++)
                    {
                        int bed = 9 + bay * 17;
                        Awning(left + bed + 1, y - 12 * level - 6, 6, level == 2 ? Garnet : Teal);
                        Place(bed - 3, level, TileID.Lamps);
                        Place(bed, level, TileID.Beds);
                        Place(bed + 5, level, TileID.Benches);
                    }
                }
                Place(43, 2, TileID.Bookcases);
                Place(39, 3, TileID.Bathtubs);
                Place(45, 3, TileID.Sinks);
                break;
            case 3: // Clock tower. The pendulum hangs through the two galleries below the face.
                Dial(c, hall.Top + 5, 5, true);
                Stroke(c, hall.Top + 11, c + 5, hall.Top + 31, Gilt);
                Disc(c + 5, hall.Top + 31, 3, Brass);
                Disc(c + 5, hall.Top + 31, 2, Amber);
                Dial(left + 19, up - 6, 4, true);
                Place(1, 0, TileID.GrandfatherClocks);
                Place(5, 0, TileID.WorkBenches);
                Place(18, 1, TileID.TinkerersWorkbench);
                Place(24, 1, TileID.GrandfatherClocks);
                Place(2, 2, TileID.Anvils);
                Place(6, 2, TileID.GrandfatherClocks);
                Place(10, 2, TileID.Lamps);
                Place(23, 3, TileID.GrandfatherClocks);
                Desk(7, 4, TileID.Candles);
                Place(3, 5, TileID.GrandfatherClocks);
                Place(23, 5, TileID.GrandfatherClocks);
                break;
            case 4: // Hanging flowers and nursery beds.
                for (int i = 0; i < 6; i++)
                {
                    int x = left + 5 + i * 7;
                    int end = hall.Top + 3 + (i * 5 % 4);
                    Panel(x, hall.Top + 1, x, end, WallID.LivingLeaf);
                    Disc(x, end, 2, WallID.LivingLeaf);
                    Disc(x, end, 1, WallID.Flower);
                    Wall(x, end, i % 2 == 0 ? Rose : Amber);
                    Place(4 + i * 7, 1, i % 2 == 0 ? TileID.PottedPlants1 : TileID.PottedPlants2);
                }
                Window(left + 8, y, Star);
                Place(2, 0, TileID.PottedPlants2);
                Place(7, 0, TileID.ClayPot);
                Place(11, 0, TileID.Benches);
                Place(16, 0, TileID.PottedPlants1);
                Place(39, 0, TileID.SeaweedPlanter);
                break;
            case 5: // A folded paper boat above the toy bench.
                for (int i = 0; i < 3; i++)
                {
                    Panel(left + 20 + i, y - 6 + i, left + 27 - i, y - 6 + i, i == 0 ? Linen : SeaBlue);
                    Panel(left + 23 - i, y - 9 + i, left + 23 + i, y - 9 + i, Chalk);
                }
                Awning(left + 4, y - 6, 4, Garnet);
                Desk(4, 0, TileID.Books);
                Place(20, 0, TileID.WorkBenches);
                Place(24, 0, TileID.Benches);
                break;
            case 6: // Star atlas below the brass telescope.
                Porthole(left + 9, y - 6, 4);
                Dial(c, up - 6, 5, false);
                int deck = up - 12;
                for (int i = 0; i < 16; i++)
                {
                    int h = deck - 4 - i / 3;
                    Panel(c + i, h - 1, c + i, h + 1, i % 5 == 0 ? Gilt : Copper);
                }
                Stroke(c + 5, deck - 5, c + 1, deck - 1, Brass);
                Stroke(c + 5, deck - 5, c + 9, deck - 1, Brass);
                Wall(c + 17, deck - 10, Star);
                Place(2, 0, TileID.Bookcases);
                Place(6, 0, TileID.Bookcases);
                Desk(13, 0, TileID.Books);
                Place(16, 1, TileID.Lamps);
                Desk(33, 1, TileID.CrystalBall);
                Place(5, 2, TileID.Bookcases);
                Desk(14, 2, TileID.Candles);
                break;
            case 7: // Library stacks flank a reading gallery.
                Window(left + 37, y, Amber);
                Desk(36, 0, TileID.Books);
                Place(43, 0, TileID.Bookcases);
                Place(47, 0, TileID.Bookcases);
                for (int level = 1; level <= 3; level++)
                {
                    int first = level == 2 ? 31 : 5;
                    for (int i = 0; i < 4; i++)
                        Place(first + i * 4, level, TileID.Bookcases);
                    Lantern(c, y - level * 12 - 7);
                    Window(left + first + 4, y - level * 12, Star);
                }
                Desk(29, 1, TileID.Candles);
                Place(42, 1, TileID.Benches);
                Desk(21, 2, TileID.Books);
                Place(5, 2, TileID.Benches);
                Place(23, 3, TileID.Pianos);
                Desk(37, 3, TileID.Candelabras);
                Place(44, 3, TileID.Bookcases);
                break;
            case 8: // A suspended hull on the mould loft.
                for (int i = -18; i <= 18; i++)
                {
                    int keel = up - 3 - i * i / 54;
                    Panel(c + i, up - 9, c + i, keel, i % 5 == 0 ? Copper : Timber);
                    Wall(c + i, keel, Gilt);
                    if (i % 12 == 0)
                        Panel(c + i, hall.Top, c + i, up - 9, Brass);
                }
                Porthole(left + 41, y - 6, 4);
                Place(30, 0, TileID.Sawmill);
                Place(36, 0, TileID.HeavyWorkBench);
                Place(42, 0, TileID.Kegs);
                Place(46, 0, TileID.WorkBenches);
                Place(6, 1, TileID.Lamps);
                Desk(15, 1, TileID.ShipInABottle);
                Place(31, 1, TileID.Benches);
                Place(42, 1, TileID.Kegs);
                break;
            case 9: // Plotting table and an island route inlaid in the chart.
                Panel(left + 3, up - 10, left + 23, up - 3, Brass);
                Panel(left + 4, up - 9, left + 22, up - 4, Teal);
                for (int i = 0; i < 6; i++)
                {
                    int dot = up - 7 + (int)(2 * Math.Sin(i * 1.5));
                    Disc(left + 6 + i * 3, dot, 1, i == 5 ? Star : Linen);
                    Wall(left + 6 + i * 3, dot, i == 0 ? Garnet : Gilt);
                }
                Dial(left + 29, up - 6, 4, false);
                Place(24, 0, TileID.Bookcases);
                Desk(31, 0, TileID.Books);
                Place(4, 1, TileID.Benches);
                Place(10, 1, TileID.Lamps);
                Desk(21, 1, TileID.Candles);
                Place(31, 1, TileID.WorkBenches);
                break;
            case 10: // Fabric rolls above the dye works.
                for (int i = 0; i < 5; i++)
                {
                    int roll = left + 6 + i * 7;
                    Finish cloth = i switch { 0 => Rose, 1 => Teal, 2 => Linen, 3 => Garnet, _ => SeaBlue };
                    int hem = up - 5 + i % 3;
                    Panel(roll - 2, up - 9, roll + 2, hem, cloth);
                    Panel(roll - 2, up - 10, roll + 2, up - 10, Brass);
                    Panel(roll - 2, hem, roll + 2, hem, Gilt);
                }
                Place(26, 0, TileID.Loom);
                Place(31, 0, TileID.DyeVat);
                Place(36, 0, TileID.Lamps);
                Place(6, 1, TileID.Loom);
                Place(12, 1, TileID.Benches);
                Desk(22, 1, TileID.Candles);
                Place(32, 1, TileID.Loom);
                break;
            case 11: // Steam pipes and alternating wheels around the core.
                Panel(left + 5, up - 7, left + 29, up - 7, Copper);
                for (int i = 0; i < 3; i++)
                {
                    int hub = left + 8 + i * 10;
                    int h = hall.Top + 5 + i % 2;
                    Panel(hub, h, hub + 1, up - 7, Copper);
                    Disc(hub, h, 4, Brass);
                    Disc(hub, h, 3, Slate);
                    Disc(hub, h, 2, i == 1 ? Star : Amber);
                    Wall(hub, h, Copper);
                    Sconce(hub, h, i == 1 ? TorchID.White : TorchID.Torch);
                }
                Place(24, 0, TileID.TinkerersWorkbench);
                Place(28, 0, TileID.Anvils);
                Place(32, 0, TileID.SteampunkBoiler);
                Place(3, 1, TileID.HeavyWorkBench);
                Place(9, 1, TileID.GrandfatherClocks);
                Place(19, 1, TileID.WorkBenches);
                Place(5, 2, TileID.Benches);
                Desk(14, 2, TileID.Candelabras);
                Place(28, 2, TileID.TinkerersWorkbench);
                break;
            case 12: // Harbour registry, archives and the captains' council.
                Window(left + 36, y, Amber);
                Place(30, 0, TileID.Bookcases);
                Desk(38, 0, TileID.Books);
                Place(46, 0, TileID.GrandfatherClocks);
                Place(6, 1, TileID.Bookcases);
                Place(10, 1, TileID.Bookcases);
                Desk(21, 1, TileID.Candles);
                Place(29, 1, TileID.Bookcases);
                Place(33, 1, TileID.Bookcases);
                Lantern(c, up - 7);
                for (int i = -1; i <= 1; i++)
                {
                    int bay = c + i * 15;
                    Panel(bay - 3, hall.Top + 1, bay + 3, hall.Top + 7, i == 0 ? Garnet : SeaBlue);
                    Panel(bay - 3, hall.Top + 6, bay + 3, hall.Top + 6, Gilt);
                    Disc(bay, hall.Top + 4, 1, Star);
                    Place(bay - left - 1, 2, TileID.Benches);
                }
                Place(17, 2, TileID.Lamps);
                Place(33, 2, TileID.Lamps);
                break;
            case 13: // Pilot's tower, with the wheel between two lookout ports.
                Desk(24, 0, TileID.ShipInABottle);
                Dial(left + 7, up - 6, 4, false);
                Place(2, 1, TileID.GrandfatherClocks);
                Place(9, 1, TileID.WorkBenches);
                Window(left + 21, up - 12, Star);
                Desk(21, 2, TileID.Books);
                Helm(c, hall.Top + 5, 2);
                Porthole(left + 5, hall.Top + 5, 3);
                Porthole(left + 23, hall.Top + 5, 3);
                Place(4, 3, TileID.Benches);
                Place(10, 3, TileID.Lamps);
                Place(21, 3, TileID.Benches);
                break;
        }
    }
}
