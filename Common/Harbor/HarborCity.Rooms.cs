using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Harbor;

internal static partial class HarborCity
{
    // Each gallery reaches the wall on the landing side. A change of stair
    // direction needs the full span below it, so both flights stay connected.
    private static (int Side, int Open) Gallery(int id, int level) => (id, level) switch
    {
        (0, _) => (1, 18),         // Net loft
        (1, _) => (-1, 17),        // Tea terrace
        (2 or 7, 2) => (-1, 0),
        (3, _) => (1, 26),         // Pendulum shaft
        (4, 1) => (-1, 22),
        (4, 2) => (-1, 34),        // Stepped conservatory
        (5, _) => (-1, 25),
        (6, 2) => (-1, 38),        // Telescope
        (7, 3) => (1, 23),
        (8, 1) => (-1, 51),
        (8, 2) => (-1, 56),        // Ship hoist
        (10, _) => (-1, 30),
        (11, 1) => (1, 30),
        (12 or 13, 1) => (-1, 0),
        (13, 2) => (1, 25),
        _ => (1, 0)
    };

    private static void Room(int id)
    {
        Rectangle bounds = Interior(id);
        Rectangle hall = bounds;
        hall.Inflate(-Shell, -Shell);
        for (int x = bounds.Left; x < bounds.Right; x++)
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            if (hall.Contains(x, y))
                Wall(x, y, Limestone);
            else
            {
                Main.tile[x, y].ResetToType(TileID.MarbleBlock);
                Wall(x, y, Slate);
            }
        }

        int left = hall.Left, right = hall.Right - 1;
        Finish beam = id is 3 or 11 ? Copper : Timber;
        Finish skirt = id switch
        {
            0 or 5 or 8 => WallID.Planked,
            2 or 7 or 12 => WallID.BorealWood,
            3 or 11 => WallID.CogWall,
            _ => WallID.SmoothSandstone
        };
        Panel(left, hall.Top, right, hall.Top, beam);
        Panel(left, hall.Top, left, hall.Bottom - 1, beam);
        Panel(right, hall.Top, right, hall.Bottom - 1, beam);
        for (int level = 0; level < Storeys(id); level++)
        {
            int floor = hall.Bottom - StoreyHeight * level;
            var (side, open) = level == 0 ? (0, 0) : Gallery(id, level);
            int a = left + (side > 0 ? open : 0), b = right - (side < 0 ? open : 0);
            Panel(a, floor - 2, b, floor - 1, skirt);
            Panel(a, floor - 3, b, floor - 3, beam);
            if (level == 0)
                continue;

            Panel(a, floor, b, floor, beam);
            for (int x = a; x <= b; x++)
                Platform(x, floor);
            foreach (int sign in new[] { -1, 1 })
            {
                int post = sign < 0 ? a : b;
                Panel(post, floor + 1, post, floor + StoreyHeight - 1, beam);
                Stroke(post, floor + 5, post - sign * 4, floor + 1, beam);
                Wall(post, floor + 5, Brass);
            }
            int landing = side > 0 ? right - 5 : left + 5;
            Stairs(landing - side * StoreyHeight, floor + StoreyHeight, side, StoreyHeight);
        }

        Furnish(id, hall);
        Portico(Entry(id));
    }

    // Use real glass. Its two tints mark sky and water even after a reload.
    // The client follows each surviving pane, including in the tall atria.
    private static void SeaWindow(int x, int floor, int radius = 5, int height = 11)
    {
        int sill = floor - 3, horizon = floor - height / 3 - 2;
        int rise = Math.Min(radius, height / 2);
        for (int dx = -radius; dx <= radius; dx++)
        {
            int top = floor - height + rise -
                (int)Math.Round(rise * Math.Sqrt(1 - dx * dx / (double)(radius * radius)));
            int col = x + dx;
            Panel(col, top, col, sill, WallID.SmoothSandstone);
            if (Math.Abs(dx) == radius)
                continue;
            Wall(col, top + 1, Timber);
            bool stile = Math.Abs(dx) == radius - 1 || (radius >= 8 && Math.Abs(dx) == radius / 3);
            for (int y = top + 2; y < sill; y++)
            {
                Finish glass = new(WallID.BlueStainedGlass,
                    y < horizon ? PaintID.DeepSkyBluePaint : PaintID.DeepTealPaint, true);
                Wall(col, y, stile ? Timber : glass);
            }
        }
        Panel(x - radius, sill, x + radius, sill, Timber);
        Panel(x - radius - 1, sill + 1, x + radius + 1, sill + 1, WallID.SmoothSandstone);
    }

    private static void Porthole(int x, int y, int radius)
    {
        Disc(x, y, radius, Brass);
        Disc(x, y, radius - 1, WallID.BlueStarryGlassWall);
        Panel(x - radius + 2, y + 1, x + radius - 2, y + 1, Teal);
        Wall(x - 1, y - 1, Star);
    }

    private static void Vine(int x, int top, int length, Finish petals)
    {
        for (int i = 0; i < length; i++)
        {
            int side = i % 2 == 0 ? 1 : -1;
            Wall(x, top + i, WallID.LivingLeaf);
            Wall(x + side, top + i, i % 3 == 1 ? petals : WallID.LivingLeaf);
        }
        Disc(x, top + length, 2, WallID.LivingLeaf);
        Disc(x, top + length, 1, petals);
        Wall(x, top + length, Amber);
    }

    // Furniture X is the leftmost tile relative to the hall. Floor is the
    // absolute supporting row, including tables used as display surfaces.
    private static void Furnish(int id, Rectangle hall)
    {
        int left = hall.Left, c = hall.Center.X, y = hall.Bottom, up = y - StoreyHeight;
        int high = up - StoreyHeight, attic = high - StoreyHeight, roof = hall.Top;
        void Place(int offset, int floor, ushort type, int direction = -1)
        {
            TileObjectData data = TileObjectData.GetTileData(type, 0);
            int x = left + offset, top = floor - data.Height;
            if (hall.Contains(new Rectangle(x, top, data.Width, data.Height)) &&
                TileObject.CanPlace(x + data.Origin.X, top + data.Origin.Y, type, 0, direction, out var placement))
                TileObject.Place(placement);
        }

        void Desk(int offset, int floor, ushort display, bool seats = true)
        {
            Place(offset - 1, floor, TileID.Tables);
            Place(offset - 1, floor - 2, display);
            if (seats)
            {
                Place(offset - 3, floor, TileID.Chairs, 1);
                Place(offset + 3, floor, TileID.Chairs);
            }
        }

        void Stacks(int first, int floor, int count)
        {
            int x = left + first;
            Panel(x - 1, floor - 6, x + 4 * count - 1, floor - 1, WallID.Planked);
            Panel(x - 1, floor - 6, x + 4 * count - 1, floor - 6, Brass);
            for (int i = 0; i < count; i++)
                Place(first + i * 4, floor, TileID.Bookcases);
        }

        void Lights(int floor, params int[] offsets)
        {
            foreach (int offset in offsets)
            {
                int x = left + offset;
                Wall(x, floor - 8, Brass);
                Wall(x, floor - 7, Amber);
                Wall(x, floor - 6, Brass);
                Sconce(x, floor - 7);
            }
        }

        switch (id)
        {
            case 0: // Salvaged portholes. A net hangs beside the sorting loft.
                for (int x = 3; x <= 15; x++)
                {
                    int drop = (16 - Math.Abs(x - 9)) / 2;
                    Panel(left + x, roof + 2, left + x, roof + drop, WallID.WroughtIronFence);
                    Wall(left + x, roof + drop, x % 3 == 0 ? Amber : Brass);
                }
                Porthole(left + 9, y - 10, 5);
                SeaWindow(left + 23, y);
                Place(3, y, TileID.SeaweedPlanter);
                Place(8, y, TileID.Kegs);
                Place(11, y, TileID.Kegs);
                Desk(21, y, TileID.ShipInABottle);
                Place(41, y, TileID.WorkBenches);
                Place(54, y, TileID.Benches);
                Place(60, y, TileID.SeaweedPlanter);
                for (int i = 0; i < 3; i++)
                    Porthole(left + 25 + 13 * i, up - 7, i == 1 ? 5 : 4);
                Place(21, up, TileID.WorkBenches);
                Place(25, up, TileID.Kegs);
                Place(28, up, TileID.Kegs);
                Desk(38, up, TileID.FishBowl);
                Place(47, up, TileID.SeaweedPlanter);
                Place(51, up, TileID.Benches);
                Lights(y, 2, 16, 42, 58);
                Lights(up, 3, 16, 31, 45, 61);
                break;
            case 1: // A bakery beneath a piano terrace, open to the bay.
                SeaWindow(left + 63, y, 7, 25);
                Vine(left + 56, roof + 1, 8, Rose);
                Vine(left + 69, roof + 1, 5, Rose);
                for (int i = -7; i <= 7; i++)
                {
                    int end = y - 7 + (Math.Abs(i) % 3 == 0 ? 0 : 1);
                    Panel(left + 24 + i, y - 11, left + 24 + i, end, (i + 7) / 3 % 2 == 0 ? Rose : Linen);
                }
                Place(3, y, TileID.Sinks);
                Place(8, y, TileID.CookingPots);
                Desk(22, y, TileID.SliceOfCake, false);
                Desk(25, y, TileID.TeaKettle, false);
                Place(28, y, TileID.Lamps);
                Desk(50, y, TileID.Bowls);
                Place(59, y, TileID.PottedPlants1);
                Place(63, y, TileID.Benches);
                Place(68, y, TileID.PottedPlants2);
                SeaWindow(left + 14, up);
                SeaWindow(left + 29, up);
                Place(9, up, TileID.Lamps);
                Desk(14, up, TileID.SliceOfCake);
                Desk(29, up, TileID.TeaKettle);
                Place(39, up, TileID.Pianos);
                Place(44, up, TileID.Benches);
                Place(51, up, TileID.PottedPlants2);
                Lights(y, 4, 16, 45, 56, 70);
                Lights(up, 6, 21, 36, 51, 69);
                break;
            case 2: // The fireplace, guest dining room, curtained beds and a rooftop bath.
                Panel(left + 7, up + 1, left + 11, y - 3, Slate);
                Panel(left + 5, y - 3, left + 13, y - 3, Timber);
                Place(8, y, TileID.Fireplace);
                Place(14, y, TileID.Benches);
                Place(21, y, TileID.Sinks);
                Place(25, y, TileID.CookingPots);
                Desk(33, y, TileID.Bowls);
                Place(55, y, TileID.GrandfatherClocks);
                Desk(63, y, TileID.Books, false);
                Place(83, y, TileID.Lamps);
                Place(86, y, TileID.PottedPlants1);
                for (int i = 0; i < 3; i++)
                {
                    int bay = 28 + 17 * i;
                    SeaWindow(left + bay, up);
                    Desk(bay, up, i == 1 ? TileID.TeaKettle : TileID.Bowls);
                }
                Place(3, up, TileID.Kegs);
                Place(8, up, TileID.CookingPots);
                Place(73, up, TileID.Pianos);
                Place(78, up, TileID.Benches);
                Place(82, up, TileID.PottedPlants2);
                for (int i = 0; i < 3; i++)
                {
                    int bed = 10 + i * 21, x = left + bed;
                    Finish curtain = i == 1 ? SeaBlue : Garnet;
                    SeaWindow(x + 1, high, 4);
                    Panel(x - 6, high - 11, x + 8, high - 11, Timber);
                    Panel(x - 6, high - 10, x - 5, high - 4, curtain);
                    Panel(x + 7, high - 10, x + 8, high - 4, curtain);
                    Place(bed - 3, high, TileID.Lamps);
                    Place(bed, high, TileID.Beds);
                    Place(bed + 5, high, TileID.Benches);
                }
                Stacks(82, high, 2);
                Stacks(4, attic, 3);
                Desk(24, attic, TileID.Candles);
                SeaWindow(c, attic, 9, 12);
                Place(37, attic, TileID.PottedPlants2);
                Place(44, attic, TileID.Benches);
                Place(51, attic, TileID.PottedPlants2);
                for (int i = 0; i < 2; i++)
                {
                    int bath = 63 + 13 * i;
                    SeaWindow(left + bath + 1, attic);
                    Place(bath, attic, TileID.Bathtubs);
                    Place(bath + 5, attic, TileID.Sinks);
                }
                Lights(y, 4, 18, 32, 55, 68, 84);
                Lights(up, 4, 20, 36, 54, 70, 85);
                Lights(high, 4, 19, 40, 61, 69, 85);
                Lights(attic, 4, 19, 35, 55, 70, 85);
                break;
            case 3: // The clock, its weights and a pendulum share a four-storey shaft.
                int face = left + 13;
                Panel(face - 10, roof + 1, face + 10, y - 3, WallID.CogWall);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int chain = face + sign * 8, end = sign < 0 ? high - 2 : up - 4;
                    Panel(chain, roof + 13, chain, end, Brass);
                    Panel(chain - 1, end, chain + 1, end + 4, Copper);
                    Panel(chain - 1, end + 1, chain + 1, end + 1, Gilt);
                }
                Stroke(face, roof + 11, face + 2, y - 11, Gilt);
                Disc(face + 2, y - 11, 4, Brass);
                Disc(face + 2, y - 11, 3, Amber);
                Dial(face, roof + 12, 10, true);
                Place(4, y, TileID.GrandfatherClocks);
                Place(10, y, TileID.WorkBenches);
                Place(16, y, TileID.TinkerersWorkbench);
                Place(22, y, TileID.Lamps);
                Place(41, y, TileID.Anvils);
                Place(55, y, TileID.HeavyWorkBench);
                Place(60, y, TileID.GrandfatherClocks);
                Dial(left + 36, up - 7, 5, true);
                Place(28, up, TileID.GrandfatherClocks);
                Place(34, up, TileID.WorkBenches);
                Place(40, up, TileID.TinkerersWorkbench);
                Place(56, up, TileID.GrandfatherClocks);
                Stacks(28, high, 2);
                Desk(40, high, TileID.Candelabras);
                Place(55, high, TileID.Benches);
                SeaWindow(left + 35, attic, 6);
                SeaWindow(left + 51, attic, 6);
                Desk(35, attic, TileID.Books);
                Place(44, attic, TileID.GrandfatherClocks);
                Place(50, attic, TileID.Benches);
                Place(56, attic, TileID.Lamps);
                Lights(y, 4, 21, 43, 59);
                Lights(up, 5, 21, 29, 43, 58);
                Lights(high, 3, 23, 29, 43, 58);
                Lights(attic, 2, 24, 28, 43, 59);
                break;
            case 4: // Descending vines mark the two nursery balconies.
                SeaWindow(left + 65, y, 10, 38);
                for (int i = 0; i < 6; i++)
                    Vine(left + 45 + 5 * i, roof + 1, 5 + i * 7 % 12, i % 2 == 0 ? Rose : WallID.Flower);
                Vine(left + 54, high + 1, 8, WallID.Flower);
                Vine(left + 54, up + 1, 5, Rose);
                SeaWindow(left + 26, y);
                Desk(26, y, TileID.ClayPot);
                Place(3, y, TileID.PottedPlants1);
                Place(8, y, TileID.Sinks);
                Place(47, y, TileID.Benches);
                Place(58, y, TileID.PottedPlants2);
                Place(62, y, TileID.PottedPlants1);
                Place(65, y, TileID.ClayPot);
                Place(68, y, TileID.PottedCrystalPlants);
                Place(72, y, TileID.PottedPlants2);
                SeaWindow(left + 31, up, 8);
                Place(3, up, TileID.SeaweedPlanter);
                Place(9, up, TileID.ClayPot);
                Place(23, up, TileID.PottedPlants2);
                Place(28, up, TileID.PottedPlants1);
                Place(34, up, TileID.PottedCrystalPlants);
                Place(39, up, TileID.Lamps);
                Place(45, up, TileID.Benches);
                Place(50, up, TileID.PottedPlants1);
                SeaWindow(left + 14, high);
                Place(9, high, TileID.PottedPlants2);
                Place(14, high, TileID.PottedCrystalPlants);
                Desk(26, high, TileID.Bottles);
                Place(35, high, TileID.Sinks);
                Place(39, high, TileID.PottedPlants1);
                Lights(y, 4, 18, 49, 55, 75);
                Lights(up, 4, 21, 40, 56, 75);
                Lights(high, 4, 21, 38, 53, 74);
                break;
            case 5: // A giant folded homework boat above the toy bench.
                int mast = left + 52;
                for (int i = 0; i < 9; i++)
                {
                    Panel(mast - i, roof + 4 + i, mast, roof + 4 + i, Linen);
                    Panel(mast + 1, roof + 4 + i, mast + i, roof + 4 + i, SeaBlue);
                }
                for (int i = 0; i < 5; i++)
                    Panel(mast - 10 + i, roof + 13 + i, mast + 10 - i, roof + 13 + i, i == 0 ? Garnet : Linen);
                for (int i = 0; i < 6; i++)
                    Wall(mast - 8 + i * 3, roof + 19 + i % 2, Teal);
                SeaWindow(left + 22, y, 4);
                Place(4, y, TileID.Benches);
                Place(9, y, TileID.Lamps);
                Place(21, y, TileID.Pianos);
                Place(43, y, TileID.WorkBenches);
                Desk(52, y, TileID.ShipInABottle);
                Place(59, y, TileID.SeaweedPlanter);
                for (int i = 0; i < 5; i++)
                {
                    int x = left + 13 + i * 5, h = roof + 2 + (4 - Math.Abs(i - 2) * 2);
                    Panel(x - 2, h, x + 2, h, Brass);
                    Disc(x, h + 1, 1, i % 2 == 0 ? Teal : Garnet);
                }
                Stacks(8, up, 2);
                Desk(22, up, TileID.Books);
                Place(30, up, TileID.Beds);
                Place(35, up, TileID.Lamps);
                Lights(y, 4, 16, 44, 60);
                Lights(up, 4, 16, 30, 42, 62);
                break;
            case 6: // Observatory. A two-storey brass-framed window behind the tripod.
                int pivot = left + 62;
                for (int dx = -18; dx <= 18; dx++)
                {
                    int x = pivot + 3 + dx;
                    int top = roof + 2 + Math.Max(0, Math.Abs(dx) - 15);
                    Wall(x, top, Brass);
                    Panel(x, top + 1, x, up - 1, Math.Abs(dx) is 12 or 18 ? Brass : WallID.BlueStarryGlassWall);
                    Wall(x, roof + 7, Brass);
                }
                for (int i = 0; i < 6; i++)
                    Wall(left + 54 + 4 * i, roof + 10 - i * 5 % 7, Star);
                Stroke(pivot, up - 12, pivot - 6, up - 1, Timber);
                Stroke(pivot, up - 12, pivot + 6, up - 1, Timber);
                for (int i = -9; i <= 15; i++)
                {
                    int h = up - 12 - i / 2, r = i < 0 ? 1 : 2;
                    Panel(pivot + i, h - r, pivot + i, h + r, i % 7 == 0 ? Gilt : Copper);
                }
                Disc(pivot, up - 11, 2, Brass);
                Wall(pivot, up - 11, Amber);
                Porthole(left + 35, y - 8, 4);
                Stacks(4, y, 3);
                Desk(24, y, TileID.Books);
                Desk(56, y, TileID.CrystalBall);
                Place(77, y, TileID.Benches);
                Place(82, y, TileID.Lamps);
                Dial(left + 32, up - 7, 6, false);
                Place(3, up, TileID.GrandfatherClocks);
                Place(9, up, TileID.Lamps);
                Place(24, up, TileID.WorkBenches);
                Place(30, up, TileID.Benches);
                Desk(42, up, TileID.Candles);
                Place(49, up, TileID.Lamps);
                Place(72, up, TileID.WorkBenches);
                Stacks(9, high, 3);
                Porthole(left + 31, high - 7, 5);
                Desk(31, high, TileID.CrystalBall);
                Place(40, high, TileID.GrandfatherClocks);
                Lights(y, 3, 17, 29, 51, 64, 80);
                Lights(up, 4, 19, 40, 50, 63, 80);
                Lights(high, 4, 21, 40, 52, 80);
                Sconce(pivot + 3, high - 7, TorchID.White);
                break;
            case 7: // A lending desk and reading galleries beside the tall west window.
                SeaWindow(left + 11, high, 9, 25);
                Stacks(4, y, 3);
                SeaWindow(left + 26, y);
                Desk(26, y, TileID.Books);
                Place(33, y, TileID.GrandfatherClocks);
                Stacks(58, y, 3);
                Place(84, y, TileID.Benches);
                Place(89, y, TileID.PottedPlants1);
                Stacks(23, up, 4);
                SeaWindow(c, up, 6);
                Desk(47, up, TileID.Candelabras);
                Stacks(57, up, 4);
                Place(78, up, TileID.Benches);
                Place(83, up, TileID.Pianos);
                Place(88, up, TileID.Lamps);
                Place(7, high, TileID.PottedPlants2);
                Desk(13, high, TileID.Books);
                Place(19, high, TileID.Lamps);
                Stacks(26, high, 5);
                Desk(53, high, TileID.Candles);
                Stacks(61, high, 3);
                Place(84, high, TileID.Benches);
                Porthole(left + 33, attic - 7, 5);
                Porthole(left + 79, attic - 7, 5);
                Desk(33, attic, TileID.Books);
                Place(40, attic, TileID.Lamps);
                Stacks(45, attic, 5);
                Place(70, attic, TileID.GrandfatherClocks);
                Desk(79, attic, TileID.Candelabras);
                Place(87, attic, TileID.PottedPlants2);
                Lights(y, 3, 18, 34, 56, 72, 88);
                Lights(up, 4, 19, 33, 40, 54, 68, 77, 90);
                Lights(high, 3, 20, 34, 48, 60, 72, 88);
                Lights(attic, 3, 20, 26, 41, 55, 70, 87);
                break;
            case 8: // A full hull hangs from two block-and-tackle hoists over the saws.
                int mid = left + 70;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int x = mid + sign * 14;
                    Panel(x - 1, roof + 1, x + 1, roof + 3, Copper);
                    Panel(x, roof + 3, x, up - 10, Brass);
                    Disc(x, roof + 6, 2, Brass);
                    Wall(x, roof + 6, Amber);
                }
                for (int dx = -23; dx <= 23; dx++)
                {
                    int deck = up - 10 - dx * dx / 130;
                    int keel = up - 1 - dx * dx / 41;
                    Panel(mid + dx, deck, mid + dx, keel, dx % 5 == 0 ? Copper : Timber);
                    Wall(mid + dx, deck, Gilt);
                    Wall(mid + dx, deck + 1, Teal);
                    Wall(mid + dx, keel, Slate);
                    if (dx % 6 == 0 && Math.Abs(dx) < 18)
                        Disc(mid + dx, deck + 4, 1, Amber);
                }
                SeaWindow(left + 29, y, 7);
                Place(4, y, TileID.Kegs);
                Place(8, y, TileID.Kegs);
                Place(23, y, TileID.Sawmill);
                Place(30, y, TileID.HeavyWorkBench);
                Place(36, y, TileID.Anvils);
                Place(59, y, TileID.Kegs);
                Place(62, y, TileID.Kegs);
                Place(69, y, TileID.Sawmill);
                Place(75, y, TileID.WorkBenches);
                Place(86, y, TileID.Benches);
                Place(91, y, TileID.Lamps);
                Porthole(left + 30, up - 7, 5);
                Place(8, up, TileID.Benches);
                Desk(30, up, TileID.ShipInABottle);
                Place(37, up, TileID.Lamps);
                Place(41, up, TileID.WorkBenches);
                Stacks(10, high, 2);
                Desk(25, high, TileID.Books);
                Place(33, high, TileID.Benches);
                Lights(y, 4, 19, 37, 59, 74, 90);
                Lights(up, 4, 20, 38, 52, 64, 76, 89);
                Lights(high, 4, 19, 34, 47, 61, 77, 92);
                break;
            case 9: // A set of sail plans below the island chart.
                for (int i = 0; i < 3; i++)
                {
                    int x = left + 7 + i * 9;
                    Panel(x - 3, y - 11, x + 3, y - 5, SeaBlue);
                    Panel(x - 3, y - 12, x + 3, y - 12, Timber);
                    Panel(x - 2, y - 6, x + 2, y - 6, Linen);
                    Stroke(x - 2, y - 8, x, y - 10, Linen);
                    Panel(x, y - 10, x, y - 7, Linen);
                    if (i > 0)
                        Stroke(x + 2, y - 8, x, y - 10, Linen);
                    if (i == 2)
                        Wall(x + 1, y - 9, Garnet);
                }
                Desk(9, y, TileID.Books);
                Desk(24, y, TileID.ShipInABottle);
                Place(47, y, TileID.WorkBenches);
                Place(51, y, TileID.Lamps);
                Stacks(65, y, 2);
                Panel(left + 4, up - 12, left + 38, up - 3, Brass);
                Panel(left + 5, up - 11, left + 37, up - 4, Teal);
                for (int i = 0; i < 29; i++)
                {
                    int x = left + 7 + i, h = up - 8 + (int)Math.Round(2 * Math.Sin(i * .35));
                    if (i % 7 == 0)
                    {
                        Disc(x, h, 1, Linen);
                        Wall(x, h, i == 0 ? Garnet : Amber);
                    }
                    else if (i % 2 == 0)
                        Wall(x, h, Gilt);
                }
                Dial(left + 48, up - 7, 5, false);
                SeaWindow(left + 63, up, 6);
                Place(6, up, TileID.Benches);
                Place(15, up, TileID.Lamps);
                Place(26, up, TileID.WorkBenches);
                Place(47, up, TileID.WorkBenches);
                Place(47, up - 1, TileID.Books);
                Desk(63, up, TileID.Candles);
                Lights(y, 2, 20, 30, 47, 57, 70);
                Lights(up, 3, 16, 30, 41, 55, 71);
                break;
            case 10: // The four sails hang unrolled beside the double-height dye floor.
                for (int i = 0; i < 4; i++)
                {
                    int x = left + 55 + 7 * i;
                    Finish cloth = i switch { 0 => Linen, 1 => Garnet, 2 => Teal, _ => SeaBlue };
                    int hem = y - 7 - i % 3 * 3;
                    Panel(x - 2, roof + 4, x + 2, hem, cloth);
                    Panel(x - 2, roof + 3, x + 2, roof + 3, Timber);
                    Panel(x - 2, hem, x + 2, hem, Gilt);
                    Wall(x, hem - 2, Amber);
                }
                SeaWindow(left + 26, y);
                Place(3, y, TileID.Sinks);
                Place(7, y, TileID.Kegs);
                Place(23, y, TileID.Loom);
                Place(29, y, TileID.Loom);
                Place(49, y, TileID.PottedPlants2);
                Place(55, y, TileID.DyeVat);
                Place(61, y, TileID.Sinks);
                Place(68, y, TileID.DyeVat);
                Place(74, y, TileID.WorkBenches);
                SeaWindow(left + 14, up);
                SeaWindow(left + 36, up, 7);
                Place(9, up, TileID.LivingLoom);
                Place(15, up, TileID.Benches);
                Place(24, up, TileID.Lamps);
                Desk(36, up, TileID.Candles);
                Place(44, up, TileID.Loom);
                Lights(y, 4, 18, 31, 49, 59, 73);
                Lights(up, 5, 21, 27, 45, 59, 73);
                break;
            case 11: // A vertical engine room with a glowing navigation core.
                Panel(left + 3, high + 1, left + 27, y - 4, WallID.CogWall);
                Panel(left + 6, high + 3, left + 7, y - 4, Copper);
                Panel(left + 23, high + 3, left + 24, y - 4, Copper);
                Panel(left + 7, up, left + 23, up + 1, Brass);
                for (int i = 0; i < 3; i++)
                {
                    int x = left + 8 + 7 * i, h = up - 7 + 7 * i, r = i == 1 ? 6 : 4;
                    Disc(x, h, r, Brass);
                    Disc(x, h, r - 1, Slate);
                    Disc(x, h, r - 2, i == 1 ? Teal : Amber);
                    Disc(x, h, 1, i == 1 ? Star : Copper);
                    Sconce(x, h, i == 1 ? TorchID.White : TorchID.Torch);
                }
                Place(4, y, TileID.SteampunkBoiler);
                Place(13, y, TileID.HeavyWorkBench);
                Place(23, y, TileID.Anvils);
                Place(28, y, TileID.Lamps);
                Place(49, y, TileID.TinkerersWorkbench);
                Place(55, y, TileID.WorkBenches);
                Place(71, y, TileID.SteampunkBoiler);
                Porthole(left + 46, up - 7, 5);
                Place(33, up, TileID.GrandfatherClocks);
                Desk(45, up, TileID.CrystalBall);
                Place(54, up, TileID.HeavyWorkBench);
                Place(69, up, TileID.Lamps);
                Place(74, up, TileID.Benches);
                SeaWindow(left + 15, high, 7);
                SeaWindow(left + 59, high, 7);
                Desk(15, high, TileID.Books);
                Stacks(28, high, 3);
                Place(46, high, TileID.TinkerersWorkbench);
                Place(57, high, TileID.Benches);
                Place(68, high, TileID.GrandfatherClocks);
                Lights(y, 6, 32, 48, 58, 72);
                Lights(up, 23, 36, 55, 71);
                Lights(high, 4, 22, 35, 49, 65, 75);
                break;
            case 12: // Registry below the archive and a three-banner council hall.
                SeaWindow(left + 30, y);
                SeaWindow(left + 61, y);
                Place(4, y, TileID.GrandfatherClocks);
                Place(9, y, TileID.Lamps);
                Desk(30, y, TileID.Books);
                Desk(61, y, TileID.Candles);
                Stacks(71, y, 3);
                Place(85, y, TileID.PottedPlants2);
                Stacks(7, up, 4);
                Stacks(28, up, 2);
                SeaWindow(c, up, 6);
                Desk(45, up, TileID.Books);
                Stacks(56, up, 3);
                Place(81, up, TileID.Benches);
                Place(86, up, TileID.Lamps);
                SeaWindow(left + 12, high, 6);
                SeaWindow(left + 78, high, 6);
                for (int i = -1; i <= 1; i++)
                {
                    int x = c + i * 14;
                    Panel(x - 4, roof + 2, x + 4, roof + 2, Brass);
                    Panel(x - 3, roof + 3, x + 3, roof + 9, i == 0 ? Garnet : SeaBlue);
                    Panel(x - 3, roof + 8, x + 3, roof + 8, Gilt);
                    Disc(x, roof + 5, 1, Star);
                    Desk(45 + 8 * i, high, i == 0 ? TileID.ShipInABottle : TileID.Candelabras, false);
                }
                Place(8, high, TileID.PottedPlants1);
                Place(15, high, TileID.Benches);
                Place(28, high, TileID.Chairs, 1);
                Place(62, high, TileID.Chairs);
                Place(73, high, TileID.Benches);
                Place(81, high, TileID.PottedPlants1);
                Lights(y, 4, 19, 37, 53, 69, 84);
                Lights(up, 3, 19, 36, 54, 68, 84);
                Lights(high, 4, 21, 38, 52, 69, 86);
                break;
            case 13: // A ship's wheel silhouetted against the tall lookout window.
                SeaWindow(left + 12, up, 10, 25);
                Helm(left + 12, high, 6);
                Porthole(left + 24, y - 7, 4);
                Place(5, y, TileID.Benches);
                Place(9, y, TileID.Lamps);
                Desk(23, y, TileID.ShipInABottle);
                Place(44, y, TileID.GrandfatherClocks);
                Stacks(51, y, 3);
                Place(7, up, TileID.PottedPlants1);
                Place(11, up, TileID.Benches);
                Place(18, up, TileID.Lamps);
                Dial(left + 36, up - 7, 5, false);
                Desk(35, up, TileID.Books);
                Place(43, up, TileID.WorkBenches);
                Place(59, up, TileID.Benches);
                Place(64, up, TileID.Lamps);
                SeaWindow(left + 36, high, 7);
                SeaWindow(left + 54, high, 7);
                Desk(36, high, TileID.Candelabras);
                Place(45, high, TileID.GrandfatherClocks);
                Place(53, high, TileID.Benches);
                Place(59, high, TileID.SeaweedPlanter);
                Lights(y, 4, 17, 45, 57, 66);
                Lights(up, 3, 22, 29, 43, 51, 65);
                Lights(high, 3, 22, 28, 45, 62);
                break;
        }
    }
}
