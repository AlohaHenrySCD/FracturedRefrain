using System;
using FracturedRefrain.Content.Tiles.Harbor;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborCity
{
    // Start is the last flat tile before the first step, measured from the left.
    // In narrow rooms climb inward over the door to keep the entrance clear.
    // Gaps leave the window or machinery open through the floor above.
    private static (int Start, int Direction, int LeftGap, int RightGap) Gallery(int id, int level) => (id, level) switch
    {
        (_, 0) => (0, 0, 0, 0),
        (0, _) => (33, -1, 0, 10),    // Net loft
        (1, _) => (28, 1, 15, 0),     // Tea terrace
        (2, 1 or 3) or (7 or 12, 2) => (36, 1, 0, 0),
        (3, _) => (26, -1, 10, 0),    // Pendulum shaft
        (4, _) => (31, 1, 15, 0),     // Conservatory
        (6, 1) => (29, 1, 0, 0),
        (6, 2) => (29, 1, 21, 0),     // Telescope
        (7, 3) => (14, -1, 0, 20),
        (8, _) => (14, -1, 0, 26),    // Ship hoist
        (10, _) => (14, -1, 0, 16),
        (11, 1) => (2, 1, 0, 14),
        (13, 3) => (26, -1, 0, 12),
        (9 or 11 or 13, _) => (2, 1, 0, 0),
        _ => (14, -1, 0, 0)
    };

    private void Room(int id)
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
                if (wallPlan == null)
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
            var (start, direction, leftGap, rightGap) = Gallery(id, level);
            int a = left + leftGap, b = right - rightGap;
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
            Stairs(left + start, floor + StoreyHeight, direction, StoreyHeight);
        }

        Furnish(id, hall);
        Portico(Entry(id));
    }

    // Use real glass. Its two tints mark sky and water even after a reload.
    // The client follows each surviving pane, including in the tall atria.
    private void SeaWindow(int x, int floor, int radius = 5, int height = 10)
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

    private void Porthole(int x, int y, int radius)
    {
        Disc(x, y, radius, Brass);
        Disc(x, y, radius - 1, WallID.BlueStarryGlassWall);
        Panel(x - radius + 2, y + 1, x + radius - 2, y + 1, Teal);
        Wall(x - 1, y - 1, Star);
    }

    // Furniture X is the leftmost tile relative to the hall. Floor is the
    // absolute supporting row, including tables used as display surfaces.
    private void Furnish(int id, Rectangle hall)
    {
        int left = hall.Left, c = hall.Center.X, y = hall.Bottom, up = y - StoreyHeight;
        int high = up - StoreyHeight, attic = high - StoreyHeight, roof = hall.Top;
        int table = ModContent.TileType<HarborTeaTableTile>(), chair = ModContent.TileType<HarborChairTile>();
        int bench = ModContent.TileType<HarborBenchTile>(), lamp = ModContent.TileType<HarborReadingLampTile>();
        int roses = ModContent.TileType<HarborRosePotTile>(), flowers = ModContent.TileType<HarborFlowerBoxTile>();
        int vine = ModContent.TileType<HarborTrailingVineTile>();
        Rectangle doorway = HarborRoomGuard.Doorway(Entry(id));

        void Place(int offset, int floor, int type, int direction = -1)
        {
            if (wallPlan != null)
                return;
            TileObjectData data = TileObjectData.GetTileData(type, 0);
            int x = left + offset, top = floor - data.Height;
            Rectangle area = new(x, top, data.Width, data.Height);
            if (!hall.Contains(area) || doorway.Intersects(area))
                return;
            if (data.AnchorBottom.tileCount > 0)
                for (int i = x; i < area.Right; i++)
                    if (Main.tile[i, floor].Slope != SlopeType.Solid)
                        return;
            if (TileObject.CanPlace(x + data.Origin.X, top + data.Origin.Y, type, 0, direction, out var placement))
                TileObject.Place(placement);
        }

        void Desk(int offset, int floor, ushort display, bool seats = true)
        {
            Place(offset - 1, floor, table);
            Place(offset - 1, floor - 2, display);
            if (seats)
            {
                Place(offset - 3, floor, chair, 1);
                Place(offset + 3, floor, chair);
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
                if (oldLamps)
                {
                    // Replay the original wall layers only for the earlier finish migration.
                    int x = left + offset;
                    Wall(x, floor - 8, Brass);
                    Wall(x, floor - 7, Amber);
                    Wall(x, floor - 6, Brass);
                }
                else
                    Place(offset - 1, floor - 6, ModContent.TileType<HarborStarLanternTile>());
            }
        }

        void Vine(int offset, int drop, int oldLength, Finish oldPetals)
        {
            if (!oldLamps)
            {
                Place(offset - 1, roof + 5 + drop, vine);
                return;
            }
            int x = left + offset, top = roof + 1;
            for (int i = 0; i < oldLength; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                Wall(x, top + i, WallID.LivingLeaf);
                Wall(x + side, top + i, i % 3 == 1 ? oldPetals : WallID.LivingLeaf);
            }
            Disc(x, top + oldLength, 2, WallID.LivingLeaf);
            Disc(x, top + oldLength, 1, oldPetals);
            Wall(x, top + oldLength, Amber);
        }

        switch (id)
        {
            case 0: // The net drops through the open end of the sorting loft.
                for (int x = 26; x <= 34; x++)
                {
                    int drop = 11 - Math.Abs(x - 30);
                    Panel(left + x, roof + 1, left + x, roof + drop, WallID.WroughtIronFence);
                    Wall(left + x, roof + drop, x % 3 == 0 ? Amber : Brass);
                }
                SeaWindow(left + 7, y);
                Porthole(left + 29, y - 7, 3);
                Place(1, y, TileID.SeaweedPlanter);
                Desk(7, y, TileID.ShipInABottle);
                Place(12, y, lamp);
                Place(25, y, TileID.Kegs);
                Place(28, y, TileID.Kegs);
                for (int i = 0; i < 3; i++)
                    Porthole(left + 5 + 8 * i, up - 6, i == 1 ? 4 : 3);
                Place(2, up, TileID.WorkBenches);
                Place(6, up, TileID.Kegs);
                Desk(13, up, TileID.FishBowl);
                Place(18, up, TileID.SeaweedPlanter);
                Place(22, up, bench);
                Lights(y, 1, 13, 24, 34);
                Lights(up, 1, 9, 17, 25, 34);
                break;
            case 1: // A striped canopy over the piano terrace, open to the bay.
                SeaWindow(left + 7, y, 6, 21);
                Vine(2, 0, 7, Rose);
                Vine(12, 1, 4, Rose);
                for (int i = -5; i <= 5; i++)
                {
                    int end = up - 6 + (Math.Abs(i) % 3 == 0 ? 0 : 1);
                    Panel(left + 21 + i, up - 10, left + 21 + i, end, (i + 5) / 2 % 2 == 0 ? Rose : Linen);
                }
                Place(1, y, TileID.Sinks);
                Desk(8, y, TileID.SliceOfCake);
                Place(13, y, TileID.CookingPots);
                Place(16, y, lamp);
                Place(36, y, bench);
                Place(40, y, flowers);
                SeaWindow(left + 32, up, 4);
                Desk(21, up, TileID.TeaKettle);
                Desk(32, up, TileID.SliceOfCake);
                Place(37, up, TileID.Pianos);
                Lights(y, 1, 14, 29, 41);
                Lights(up, 14, 27, 38);
                break;
            case 2: // Hearth, dining room, curtained beds and a rooftop bath.
                Panel(left + 2, up + 1, left + 6, y - 3, Slate);
                Panel(left + 1, y - 3, left + 7, y - 3, Timber);
                Place(3, y, TileID.Fireplace);
                Place(8, y, bench);
                SeaWindow(left + 16, y);
                Desk(16, y, TileID.Bowls);
                Place(21, y, lamp);
                Place(34, y, TileID.Kegs);
                Place(44, y, TileID.GrandfatherClocks);
                Place(48, y, TileID.Sinks);
                Place(4, up, TileID.CookingPots);
                Place(16, up, TileID.Sinks);
                for (int i = 0; i < 2; i++)
                {
                    int bay = 24 + 12 * i;
                    SeaWindow(left + bay, up);
                    Desk(bay, up, i == 0 ? TileID.TeaKettle : TileID.Bowls);
                }
                Place(43, up, TileID.Pianos);
                for (int i = 0; i < 2; i++)
                {
                    int bed = 9 + i * 17, x = left + bed;
                    Finish curtain = i == 0 ? SeaBlue : Garnet;
                    SeaWindow(x + 1, high, 4);
                    Panel(x - 6, high - 11, x + 8, high - 11, Timber);
                    Panel(x - 6, high - 10, x - 5, high - 4, curtain);
                    Panel(x + 7, high - 10, x + 8, high - 4, curtain);
                    Place(bed - 3, high, lamp);
                    Place(bed, high, TileID.Beds);
                    Place(bed + 5, high, bench);
                }
                Stacks(42, high, 2);
                Stacks(3, attic, 2);
                Desk(15, attic, TileID.Candles);
                SeaWindow(c, attic, 6);
                Place(20, attic, roses);
                Place(24, attic, bench);
                Place(29, attic, roses);
                SeaWindow(left + 40, attic);
                Place(39, attic, TileID.Bathtubs);
                Place(45, attic, TileID.Sinks);
                Lights(y, 1, 10, 22, 35, 48);
                Lights(up, 3, 17, 30, 43);
                Lights(high, 2, 18, 35, 48);
                Lights(attic, 3, 18, 33, 48);
                break;
            case 3: // A pendulum and two weights run down the six-storey clock tower.
                int face = left + 5, works = attic - StoreyHeight, tower = works - StoreyHeight;
                Panel(left + 1, roof + 1, left + 9, y - 3, WallID.CogWall);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int chain = face + sign * 3, end = sign < 0 ? attic : high;
                    Panel(chain, roof + 6, chain, end, Brass);
                    Panel(chain - 1, end, chain + 1, end + 4, Copper);
                    Panel(chain - 1, end + 1, chain + 1, end + 1, Gilt);
                }
                Stroke(face, roof + 6, face + 1, y - 9, Gilt);
                Disc(face + 1, y - 9, 3, Brass);
                Disc(face + 1, y - 9, 2, Amber);
                Dial(face, roof + 6, 5, true);
                Place(1, y, TileID.GrandfatherClocks);
                Place(5, y, TileID.WorkBenches);
                Place(20, y, TileID.Anvils);
                Place(26, y, lamp);
                Dial(left + 17, up - 6, 4, true);
                Place(11, up, TileID.GrandfatherClocks);
                Place(17, up, TileID.TinkerersWorkbench);
                Place(26, up, TileID.GrandfatherClocks);
                Place(11, high, TileID.Anvils);
                Place(16, high, TileID.HeavyWorkBench);
                Place(26, high, lamp);
                Stacks(11, attic, 1);
                Place(16, attic, TileID.WorkBenches);
                Place(26, attic, TileID.GrandfatherClocks);
                SeaWindow(left + 17, works, 4);
                Desk(18, works, TileID.Candles);
                Place(26, works, lamp);
                SeaWindow(left + 20, tower);
                Place(11, tower, TileID.GrandfatherClocks);
                Desk(20, tower, TileID.Books);
                Place(26, tower, TileID.GrandfatherClocks);
                foreach (int floor in new[] { y, up, high, attic, works, tower })
                    Lights(floor, 10, 23, 27);
                break;
            case 4: // Vines trail over the sea window and the nursery balcony.
                SeaWindow(left + 7, y, 6, 21);
                for (int i = 0; i < 3; i++)
                    Vine(2 + i * 5, i % 2, i == 1 ? 3 : 7 + i, i == 1 ? Rose : WallID.Flower);
                Place(2, y, roses);
                Place(7, y, TileID.ClayPot);
                Place(11, y, bench);
                Place(16, y, flowers);
                Place(38, y, TileID.SeaweedPlanter);
                Place(42, y, TileID.PottedCrystalPlants);
                SeaWindow(left + 23, up);
                for (int i = 0; i < 3; i++)
                    Vine(31 + 5 * i, i % 2, 3 + i % 2 * 2, i == 1 ? WallID.Flower : Rose);
                Place(16, up, flowers);
                Desk(23, up, TileID.Bottles);
                Place(29, up, TileID.Sinks);
                Place(33, up, TileID.PottedCrystalPlants);
                Place(39, up, roses);
                Lights(y, 1, 14, 31, 43);
                Lights(up, 15, 29, 44);
                break;
            case 5: // Folded paper boat above the toy bench.
                int mast = left + 23;
                for (int i = 0; i < 4; i++)
                {
                    Panel(mast - i, roof + 1 + i, mast, roof + 1 + i, Linen);
                    Panel(mast + 1, roof + 1 + i, mast + i, roof + 1 + i, SeaBlue);
                }
                for (int i = 0; i < 3; i++)
                    Panel(mast - 4 + i, roof + 5 + i, mast + 4 - i, roof + 5 + i, i == 0 ? Garnet : Linen);
                SeaWindow(left + 5, y, 4);
                Desk(5, y, TileID.ShipInABottle);
                Place(20, y, TileID.WorkBenches);
                Place(24, y, bench);
                Lights(y, 1, 11, 28);
                break;
            case 6: // A two-storey brass-framed window behind the telescope.
                int pivot = left + 10;
                for (int dx = -9; dx <= 9; dx++)
                {
                    int x = pivot + dx;
                    int top = roof + 1 + Math.Max(0, Math.Abs(dx) - 6);
                    Wall(x, top, Brass);
                    Panel(x, top + 1, x, up - 1, Math.Abs(dx) is 6 or 9 ? Brass : WallID.BlueStarryGlassWall);
                    Wall(x, roof + 6, Brass);
                }
                for (int i = 0; i < 5; i++)
                    Wall(pivot - 7 + 3 * i, roof + 8 - i * 5 % 6, Star);
                Stroke(pivot, up - 9, pivot - 5, up - 1, Timber);
                Stroke(pivot, up - 9, pivot + 5, up - 1, Timber);
                for (int i = -6; i <= 8; i++)
                {
                    int h = up - 10 - i / 2, r = i < 0 ? 1 : 2;
                    Panel(pivot + i, h - r, pivot + i, h + r, i % 5 == 0 ? Gilt : Copper);
                }
                Disc(pivot, up - 9, 2, Brass);
                Wall(pivot, up - 9, Amber);
                Stacks(2, y, 2);
                Porthole(left + 14, y - 6, 4);
                Desk(14, y, TileID.Books);
                Place(36, y, bench);
                Place(42, y, lamp);
                Place(2, up, lamp);
                Place(16, up, TileID.WorkBenches);
                Dial(left + 25, up - 6, 5, false);
                Desk(25, up, TileID.CrystalBall);
                Place(36, up, TileID.GrandfatherClocks);
                Stacks(22, high, 2);
                SeaWindow(left + 35, high);
                Desk(35, high, TileID.Candles);
                Place(41, high, lamp);
                Lights(y, 2, 10, 20, 30, 41);
                Lights(up, 1, 19, 31, 42);
                Lights(high, 1, 20, 29, 42);
                Sconce(pivot, high - 7, TorchID.White);
                break;
            case 7: // A lending desk and two reading galleries beside the tall window.
                SeaWindow(left + 40, high, 8, 21);
                Place(4, y, bench);
                Place(16, y, lamp);
                SeaWindow(left + 34, y);
                Desk(34, y, TileID.Books);
                Stacks(41, y, 2);
                Stacks(5, up, 4);
                SeaWindow(c, up, 4);
                Desk(25, up, TileID.Candelabras);
                Stacks(31, up, 1);
                Place(43, up, TileID.Pianos);
                Place(48, up, lamp);
                Place(5, high, bench);
                Stacks(16, high, 3);
                Place(29, high, TileID.GrandfatherClocks);
                Desk(40, high, TileID.Candles);
                Place(45, high, roses);
                Stacks(4, attic, 4);
                Porthole(left + 24, attic - 6, 4);
                Desk(24, attic, TileID.Books);
                Place(29, attic, lamp);
                Lights(y, 2, 15, 28, 40, 49);
                Lights(up, 3, 19, 31, 46);
                Lights(high, 3, 15, 31, 49);
                Lights(attic, 3, 17, 30, 49);
                break;
            case 8: // A hull hangs from two block-and-tackle hoists over the saws.
                int mid = left + 37;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int x = mid + sign * 7;
                    Panel(x - 1, roof + 1, x + 1, roof + 2, Copper);
                    Panel(x, roof + 2, x, y - 13, Brass);
                    Disc(x, roof + 4, 2, Brass);
                    Wall(x, roof + 4, Amber);
                }
                for (int dx = -11; dx <= 11; dx++)
                {
                    int deck = y - 12 - dx * dx / 55;
                    int keel = y - 6 - dx * dx / 16;
                    Panel(mid + dx, deck, mid + dx, keel, dx % 4 == 0 ? Copper : Timber);
                    Wall(mid + dx, deck, Gilt);
                    Wall(mid + dx, deck + 1, Teal);
                    Wall(mid + dx, keel, Slate);
                    if (dx % 4 == 0 && Math.Abs(dx) < 8)
                        Wall(mid + dx, deck + 3, Amber);
                }
                SeaWindow(left + 8, y);
                Place(3, y, TileID.Kegs);
                Place(7, y, TileID.Kegs);
                Place(15, y, TileID.Anvils);
                Place(30, y, TileID.Sawmill);
                Place(36, y, TileID.HeavyWorkBench);
                Place(42, y, TileID.Kegs);
                Place(46, y, TileID.WorkBenches);
                Porthole(left + 15, up - 6, 4);
                Place(5, up, bench);
                Desk(15, up, TileID.ShipInABottle);
                Place(21, up, lamp);
                Lights(y, 1, 14, 26, 49);
                Lights(up, 3, 10, 23, 37, 49);
                break;
            case 9: // A set of sail plans below the island chart.
                for (int i = 0; i < 2; i++)
                {
                    int x = left + 23 + i * 9;
                    Panel(x - 3, y - 10, x + 3, y - 5, SeaBlue);
                    Panel(x - 3, y - 11, x + 3, y - 11, Timber);
                    Panel(x - 2, y - 6, x + 2, y - 6, Linen);
                    Stroke(x - 2, y - 8, x, y - 10, Linen);
                    Panel(x, y - 10, x, y - 7, Linen);
                    if (i == 1)
                    {
                        Stroke(x + 2, y - 8, x, y - 10, Linen);
                        Wall(x + 1, y - 9, Garnet);
                    }
                }
                Place(1, y, lamp);
                Place(7, y, TileID.WorkBenches);
                Place(24, y, TileID.Bookcases);
                Desk(31, y, TileID.ShipInABottle);
                Panel(left + 2, up - 10, left + 20, up - 3, Brass);
                Panel(left + 3, up - 9, left + 19, up - 4, Teal);
                for (int i = 0; i < 15; i++)
                {
                    int x = left + 4 + i, h = up - 7 + (int)Math.Round(2 * Math.Sin(i * .65));
                    if (i % 4 == 0)
                    {
                        Disc(x, h, 1, Linen);
                        Wall(x, h, i == 0 ? Garnet : Amber);
                    }
                    else if (i % 2 == 0)
                        Wall(x, h, Gilt);
                }
                SeaWindow(left + 28, up);
                Place(4, up, bench);
                Place(10, up, lamp);
                Place(18, up, TileID.WorkBenches);
                Place(18, up - 1, TileID.Books);
                Desk(28, up, TileID.Candles);
                Lights(y, 2, 11, 19, 28);
                Lights(up, 1, 21, 35);
                break;
            case 10: // The four sails hang unrolled beside the dye floor.
                for (int i = 0; i < 4; i++)
                {
                    int x = left + 26 + 4 * i;
                    Finish cloth = i switch { 0 => Linen, 1 => Garnet, 2 => Teal, _ => SeaBlue };
                    int hem = y - 6 - i % 3 * 2;
                    Panel(x - 1, roof + 3, x + 1, hem, cloth);
                    Panel(x - 1, roof + 2, x + 1, roof + 2, Timber);
                    Panel(x - 1, hem, x + 1, hem, Gilt);
                    Wall(x, hem - 2, Amber);
                }
                Place(3, y, TileID.Sinks);
                Place(7, y, TileID.Kegs);
                Place(26, y, TileID.Loom);
                Place(31, y, TileID.DyeVat);
                Place(36, y, lamp);
                SeaWindow(left + 15, up);
                Place(5, up, TileID.LivingLoom);
                Desk(15, up, TileID.Candles);
                Place(21, up, TileID.Loom);
                Lights(y, 2, 12, 24, 36);
                Lights(up, 3, 9, 22, 36);
                break;
            case 11: // A vertical engine room with a glowing navigation core.
                Panel(left + 22, high + 1, left + 34, y - 4, WallID.CogWall);
                Panel(left + 24, high + 2, left + 25, y - 4, Copper);
                Panel(left + 31, high + 2, left + 32, y - 4, Copper);
                Panel(left + 23, up, left + 33, up + 1, Brass);
                for (int i = 0; i < 3; i++)
                {
                    int x = left + 25 + 3 * i, h = up - 7 + 6 * i, r = i == 1 ? 4 : 3;
                    Disc(x, h, r, Brass);
                    Disc(x, h, r - 1, Slate);
                    Disc(x, h, r - 2, i == 1 ? Teal : Amber);
                    Wall(x, h, i == 1 ? Star : Copper);
                    Sconce(x, h, i == 1 ? TorchID.White : TorchID.Torch);
                }
                Place(1, y, lamp);
                Place(7, y, TileID.HeavyWorkBench);
                Place(24, y, TileID.TinkerersWorkbench);
                Place(28, y, TileID.Anvils);
                Place(32, y, TileID.SteampunkBoiler);
                Porthole(left + 11, up - 6, 4);
                Place(1, up, lamp);
                Place(9, up, TileID.GrandfatherClocks);
                Place(17, up, TileID.WorkBenches);
                SeaWindow(left + 24, high, 6);
                Stacks(3, high, 2);
                Place(12, high, bench);
                Desk(24, high, TileID.CrystalBall);
                Place(31, high, TileID.TinkerersWorkbench);
                Lights(y, 1, 11, 21);
                Lights(up, 1, 18, 34);
                Lights(high, 3, 15, 33);
                break;
            case 12: // Registry below the archive and a three-banner council hall.
                Place(4, y, TileID.GrandfatherClocks);
                Place(16, y, lamp);
                Stacks(30, y, 2);
                SeaWindow(left + 43, y);
                Desk(43, y, TileID.Books);
                Place(48, y, flowers);
                Stacks(5, up, 3);
                SeaWindow(left + 23, up);
                Desk(23, up, TileID.Candles);
                Stacks(29, up, 2);
                Place(42, up, bench);
                Place(48, up, lamp);
                SeaWindow(left + 6, high, 4);
                SeaWindow(left + 44, high, 4);
                for (int i = -1; i <= 1; i++)
                {
                    int x = c + i * 9;
                    Panel(x - 4, roof + 1, x + 4, roof + 1, Brass);
                    Panel(x - 3, roof + 2, x + 3, roof + 7, i == 0 ? Garnet : SeaBlue);
                    Panel(x - 3, roof + 7, x + 3, roof + 7, Gilt);
                    Disc(x, roof + 4, 1, Star);
                    Desk(25 + 9 * i, high, i == 0 ? TileID.ShipInABottle : TileID.Candelabras, false);
                }
                Place(4, high, flowers);
                Place(8, high, bench);
                Place(12, high, chair, 1);
                Place(38, high, chair);
                Place(40, high, bench);
                Place(45, high, flowers);
                Lights(y, 2, 15, 29, 37, 49);
                Lights(up, 3, 16, 30, 46);
                Lights(high, 1, 11, 20, 30, 39, 49);
                break;
            case 13: // A ship's wheel silhouetted against the tall lookout window.
                SeaWindow(left + 22, high, 5, 21);
                Helm(left + 22, attic, 3);
                Porthole(left + 24, y - 6, 4);
                Place(1, y, lamp);
                Desk(24, y, TileID.ShipInABottle);
                Dial(left + 17, up - 6, 5, false);
                Place(1, up, lamp);
                Place(9, up, TileID.WorkBenches);
                Place(18, up, TileID.GrandfatherClocks);
                Stacks(22, up, 1);
                Place(1, high, lamp);
                Desk(8, high, TileID.Books);
                Place(17, high, bench);
                SeaWindow(left + 8, attic);
                Desk(8, attic, TileID.Candelabras);
                Place(14, attic, lamp);
                Lights(y, 1, 17);
                Lights(up, 1, 11, 25);
                Lights(high, 1, 15, 27);
                Lights(attic, 2, 15, 27);
                break;
        }
    }
}
