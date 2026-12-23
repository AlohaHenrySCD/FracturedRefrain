using System.Collections.Generic;
using System.Linq;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Tiles;
using FracturedRefrain.Content.Walls;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.Utilities;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.Systems;

internal static class GrandLibraryBuilder
{
    internal static Rectangle Site(int x, int y) => new(x - 82, y - 36, 164, 234);

    internal static bool CanClear(Rectangle site)
    {
        int freeChests = 0;
        foreach (Chest chest in Main.chest)
        {
            if (chest == null)
                freeChests++;
            else if (site.Intersects(new Rectangle(chest.x, chest.y, 2, 2)))
                return false;
        }
        if (freeChests < TreasureCount)
            return false;
        foreach (Point16 p in TileEntity.ByPosition.Keys)
            if (site.Contains(p.X, p.Y))
                return false;
        for (int i = site.Left; i < site.Right; i++)
        {
            for (int j = site.Top; j < site.Bottom; j++)
            {
                Tile t = Main.tile[i, j];
                if (t.WallType == WallID.LihzahrdBrickUnsafe || t.LiquidAmount > 0 && t.LiquidType == LiquidID.Shimmer ||
                    t.HasTile && (Main.tileContainer[t.TileType] || Main.tileSign[t.TileType] ||
                    Main.tileDungeon[t.TileType] || t.TileType is TileID.LihzahrdBrick or TileID.DemonAltar ||
                    t.TileType == ModContent.TileType<NeutroniumTile>()))
                    return false;
            }
        }
        return true;
    }

    private static void Block(int x, int y, int type) => Main.tile[x, y].ResetToType((ushort)type);

    private static void Furniture(int x, int y, int width, int height, int type, int frameX = 0)
    {
        for (int i = 0; i < width; i++)
            for (int j = 0; j < height; j++)
            {
                Tile t = Main.tile[x + i, y + j];
                t.ResetToType((ushort)type);
                t.TileFrameX = (short)(frameX + i * 18);
                t.TileFrameY = (short)(j * 18);
            }
    }

    private static void Light(int x, int y) => WorldGen.PlaceTile(x, y, TileID.Torches, mute: true);

    internal static void Build(int x, int y, Maze maze)
    {
        Hall(x, y);
        Vault(x, maze);
        int shell = Paper;
        // The shaft never narrows below the four moving columns.
        for (int i = x - 5; i < x + 5; i++)
            for (int j = y + 1; j <= VaultBounds.Top + 1; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                if (i > x - 5 && i < x + 4)
                    t.WallType = (ushort)ModContent.WallType<LibraryVaultWall>();
                if (i < x - 3 || i >= x + 3)
                    Block(i, j, shell);
                else if (i == x - 3 || i == x + 2)
                    Block(i, j, Binding);
                else if (i == x - 1)
                    Block(i, j, Chain);
                else if (i == x + 1 && j == y + 7)
                    Block(i, j, Lamp);
            }

        int shelf = ModContent.TileType<SlidingBookshelfTile>();
        Furniture(BookshelfOrigin.X, BookshelfOrigin.Y, 4, 5, shelf);
        Furniture(InsideSwitch.X, InsideSwitch.Y, 1, 1, shelf, 72);
    }

    private static void Hall(int x, int y)
    {
        for (int dx = -34; dx <= 34; dx++)
        {
            int i = x + dx;
            int roof = y - 36 + System.Math.Abs(dx) / 4;
            for (int j = y - 36; j <= y; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                if (j < roof)
                    continue;
                if (j == roof || j == roof + 1 && j <= y - 28)
                    Block(i, j, TileID.GrayBrick);
                if (System.Math.Abs(dx) > 32)
                    continue;
                if (System.Math.Abs(dx) < 32 && j > roof && (j < y || dx is >= -2 and <= 1))
                    t.WallType = dx % 8 == 0 ? WallID.Planked : WallID.Wood;
                if (j == y || j == y - 28 || j == y - 20 || j == y - 10 ||
                    System.Math.Abs(dx) == 32 || j < y - 20 && j > y - 28 && dx % 16 == 0)
                    Block(i, j, j == y ? TileID.GrayBrick : TileID.WoodBlock);
            }
            if (System.Math.Abs(dx) <= 32)
                for (int j = y + 1; j < y + 14 && !WorldGen.SolidTile(i, j); j++)
                    Block(i, j, TileID.GrayBrick);
        }

        foreach (int side in new[] { -1, 1 })
        {
            int door = x + side * 32;
            Block(door + side, y, TileID.GrayBrick);
            Block(door + side * 2, y, TileID.GrayBrick);
            for (int j = y - 3; j < y; j++)
                Main.tile[door, j].ClearTile();
            WorldGen.PlaceDoor(door, y - 2, TileID.ClosedDoor);
            for (int dx = 0; dx < 4; dx++)
                Block(x + side * (18 + dx), y - 10, TileID.Platforms);
            for (int j = y - 9; j < y; j++)
                Block(x + side * 20, j, TileID.Rope);
            for (int dx = 0; dx < 3; dx++)
                for (int level = 0; level < 2; level++)
                    Furniture(x + side * (23 + dx * 3) - 1, y - 4 - level * 4, 3, 4,
                        ModContent.TileType<LibraryLoreShelfTile>());
            Light(x + side * 16, y - 6);
            Light(x + side * 5, y - 6);
            Light(x + side * 15, y - 16);
            Light(x + side * 28, y - 16);
        }
        for (int dx = -14; dx < -6; dx++)
            Block(x + dx, y - 1, TileID.WoodBlock);
        WorldGen.PlaceTile(x - 12, y - 2, TileID.Books, mute: true);
        WorldGen.Place3x4(x + 11, y - 1, TileID.Bookcases, 0);
        WorldGen.PlaceTile(x - 27, y - 11, TileID.Fireplace, mute: true);
        WorldGen.Place3x2(x - 23, y - 11, TileID.Benches, 1);
        // The desk bay under the left arched window now holds the washbasin.
        foreach (int dx in new[] { 0, 10, 26 })
        {
            WorldGen.Place3x2(x + dx, y - 11, TileID.Tables);
            WorldGen.PlaceTile(x + dx - 2, y - 11, TileID.Chairs, mute: true);
        }
        Furniture(x + 26, y - 14, 2, 2, ModContent.TileType<LibraryComputerTile>());

        for (int room = 0; room < 4; room++)
        {
            int left = x - 32 + 16 * room;
            for (int dx = 10; dx <= 13; dx++)
                Block(left + dx, y - 20, TileID.Platforms);
            WorldGen.Place3x2(left + 4, y - 21, TileID.Tables);
            WorldGen.PlaceTile(left + 6, y - 21, TileID.Chairs, mute: true);
            Light(left + 4, y - 25);
            for (int j = y - 19; j <= y - 15; j++)
                Block(left + 12, j, TileID.Rope);
        }
        LibraryWashbasin.Place(x, y);
    }

    internal const int Columns = 8, Rows = 4, CellCount = Columns * Rows, Entrance = 3;
    private const int TreasureCount = 5;
    private const int CellWidth = 20, CellHeight = 22, RoomWidth = 17, RoomHeight = 19;
    private static int Paper => ModContent.TileType<SketchPaperBlockTile>();
    private static int Eraser => ModContent.TileType<EraserBlockTile>();
    private static int Binding => ModContent.TileType<NotebookBindingTile>();
    private static int Ruler => ModContent.TileType<RulerPlatformTile>();
    private static int Chain => ModContent.TileType<PaperclipChainTile>();
    private static int Lamp => ModContent.TileType<SketchLampTile>();

    internal static Rectangle Room(int cell) => new(VaultBounds.Left + 3 + cell % Columns * CellWidth,
        VaultBounds.Top + 3 + cell / Columns * CellHeight, RoomWidth, RoomHeight);

    private static IEnumerable<int> Neighbors(int cell)
    {
        if (cell % Columns > 0) yield return cell - 1;
        if (cell % Columns < Columns - 1) yield return cell + 1;
        if (cell >= Columns) yield return cell - Columns;
        if (cell < CellCount - Columns) yield return cell + Columns;
    }

    private static void Connect(List<int>[] links, int a, int b)
    {
        links[a].Add(b);
        links[b].Add(a);
    }

    private static void Explore(List<int>[] links, int cell, UnifiedRandom random)
    {
        // A non-empty adjacency list marks a visited room, including both halves of the foyer.
        int[] choices = Neighbors(cell).ToArray();
        for (int n = choices.Length; n > 0; n--)
        {
            int index = random.Next(n);
            int next = choices[index];
            choices[index] = choices[n - 1];
            if (links[next].Count != 0)
                continue;
            Connect(links, cell, next);
            Explore(links, next, random);
        }
    }

    internal sealed record Maze(List<int>[] Links, List<int> Route, int[] Treasure);

    internal static Maze PlanMaze(int x, int y, bool fresh = false)
    {
        UnifiedRandom random = WorldGen.gen ? WorldGen.genRand :
            fresh ? new UnifiedRandom(Main.rand.Next()) :
            new UnifiedRandom(unchecked(Main.ActiveWorldFileData.Seed ^ (x * 397) ^ (y * 7919)));
        // Preserve dead ends when adding loops. Only accept shortest paths with matching
        // arrows (left, right, down). Leave the site untouched if no layout qualifies.
        for (int attempt = 0; attempt < 64; attempt++)
        {
            List<int>[] links = Enumerable.Range(0, CellCount).Select(_ => new List<int>()).ToArray();
            Connect(links, Entrance, Entrance + 1);
            Explore(links, Entrance + random.Next(2), random);
            var shortcuts = (from a in Enumerable.Range(0, CellCount)
                             from b in Neighbors(a)
                             where b > a && !links[a].Contains(b) && links[a].Count > 1 && links[b].Count > 1
                             select (a, b)).ToList();
            int loops = random.Next(3, 5);
            if (shortcuts.Count < loops)
                continue;
            for (int n = 0; n < loops; n++)
            {
                int index = random.Next(shortcuts.Count);
                (int a, int b) = shortcuts[index];
                Connect(links, a, b);
                shortcuts.RemoveAt(index);
            }

            int[] distance = Enumerable.Repeat(-1, CellCount).ToArray();
            int[] previous = new int[CellCount];
            Queue<int> queue = new();
            distance[Entrance] = 0;
            queue.Enqueue(Entrance);
            while (queue.TryDequeue(out int cell))
                foreach (int next in links[cell])
                {
                    if (distance[next] != -1)
                        continue;
                    distance[next] = distance[cell] + 1;
                    previous[next] = cell;
                    queue.Enqueue(next);
                }

            int[] leaves = Enumerable.Range(0, CellCount)
                .Where(c => distance[c] >= 4 && links[c].Count == 1)
                .OrderByDescending(c => distance[c]).ToArray();
            if (leaves.Length < TreasureCount)
                continue;
            foreach (int exit in new[] { 24, 25, 30, 31 }.OrderByDescending(c => distance[c]))
            {
                List<int> route = [exit];
                while (route[^1] != Entrance && previous[route[^1]] != route[^1] + Columns)
                    route.Add(previous[route[^1]]);
                if (route[^1] != Entrance)
                    continue;
                int[] treasure = leaves.Where(c => c != exit).Take(TreasureCount).ToArray();
                if (treasure.Length == TreasureCount)
                {
                    route.Reverse();
                    return new Maze(links, route, treasure);
                }
            }
        }
        return null;
    }

    private static void Vault(int x, Maze maze)
    {
        var (links, route, treasure) = maze;
        Rectangle v = VaultBounds;
        int shell = Paper;
        int gallery = v.Bottom - 92;
        ushort grid = (ushort)ModContent.WallType<LibraryVaultWall>();
        ushort lined = (ushort)ModContent.WallType<LinedNotebookWall>();
        for (int i = v.Left; i < v.Right; i++)
            for (int j = v.Top; j < v.Bottom; j++)
            {
                Tile tile = Main.tile[i, j];
                tile.ClearEverything();
                if (i > v.Left && i < v.Right - 1 && j > v.Top && j < v.Bottom - 1)
                    tile.WallType = j < gallery ? lined : grid;
                if (i < v.Left + 2 || i >= v.Right - 2 || j < v.Top + 2 || j >= v.Bottom - 2)
                    Block(i, j, shell);
                else if (j < gallery)
                    Block(i, j, Paper);
            }

        for (int cell = 0; cell < CellCount; cell++)
        {
            Rectangle room = Room(cell);
            Clear(room);
            Block(room.Left + 2, room.Top + 5, Lamp);
            Block(room.Right - 3, room.Top + 13, Lamp);
            if (treasure.Contains(cell))
                LineAlcove(room, grid);
        }

        for (int cell = 0; cell < CellCount; cell++)
        {
            Rectangle room = Room(cell);
            if (cell % Columns < Columns - 1 && cell < CellCount - Columns)
                Block(room.Right + 1, room.Bottom + 1, Eraser);
            if (cell == Entrance)
                Clear(new Rectangle(room.Right, v.Top + 2, 5, RoomHeight + 1));
            else if (links[cell].Contains(cell + 1))
            {
                Clear(new Rectangle(room.Right, room.Bottom - 8, 3, 8));
                for (int i = room.Right; i < room.Right + 3; i++)
                {
                    Block(i, room.Bottom - 9, Eraser);
                    Block(i, room.Bottom, Eraser);
                }
            }
            if (links[cell].Contains(cell + Columns))
                Passage(room, false);
        }

        Gallery(x, gallery);
        Passage(Room(route[^1]), true);
        for (int n = 0; n < route.Count; n++)
        {
            int cell = route[n];
            Rectangle room = Room(cell);
            bool exit = n == route.Count - 1;
            int style = exit ? 3 : (route[n + 1] - cell) switch { -1 => 0, 1 => 1, _ => 2 };
            Furniture(room.Center.X, exit ? room.Bottom - 5 : room.Top + 4,
                2, 2, ModContent.TileType<SketchSignpostTile>(), style * 36);
        }
        for (int j = v.Top + 2; j < Room(Entrance).Bottom; j++)
            Block(x - 1, j, Chain);

        // Carve all links before checking furniture supports, including the gallery arch.
        for (int cell = 0; cell < CellCount; cell++)
            FurnishRoom(cell, links[cell], treasure.Contains(cell), cell == route[^1]);
        FurnishGallery(x, gallery, Room(route[^1]).Center.X);
    }

    private static void Clear(Rectangle area)
    {
        for (int i = area.Left; i < area.Right; i++)
            for (int j = area.Top; j < area.Bottom; j++)
                Main.tile[i, j].ClearTile();
    }

    private static void Passage(Rectangle room, bool exit)
    {
        int x = room.Center.X, y = room.Bottom;
        int half = exit ? 5 : 3;
        // The last two tiles of the maze floor form the top half of the divider.
        int depth = exit ? 4 : 3;
        Clear(new Rectangle(x - half, y, half * 2, depth));
        for (int j = y - (exit ? 4 : 0); j < y + depth; j++)
        {
            int trim = exit && (j == y - 4 || j >= y) ? Eraser : Binding;
            Block(x - half - 1, j, trim);
            Block(x + half, j, trim);
        }
        if (exit)
            for (int step = 1; step <= 2; step++)
            {
                Block(x - half - 1 + step, y - 4 - step, Eraser);
                Block(x + half - step, y - 4 - step, Eraser);
            }
        int length = exit ? depth + 27 : CellHeight;
        for (int dy = -2; dy < length; dy++)
        {
            Block(x - 2, y + dy, Chain);
            if (dy % 5 == 0)
                for (int dx = -1; dx < half; dx++)
                    Block(x + dx, y + dy, Ruler);
        }
    }

    private static void LineAlcove(Rectangle room, ushort grid)
    {
        for (int i = room.Left - 1; i <= room.Right; i++)
            for (int j = room.Top - 1; j <= room.Bottom; j++)
            {
                if (room.Contains(i, j))
                {
                    Tile tile = Main.tile[i, j];
                    tile.WallType = grid;
                }
                else
                    Block(i, j, Eraser);
            }
    }

    // Layout coordinates are top-left. Let tML choose the correct frames and chair alternate.
    private static void Place<T>(int left, int top, int variant = 0, int direction = -1) where T : NotebookFurniture
    {
        int type = ModContent.TileType<T>();
        Point16 origin = TileObjectData.GetTileData(type, 0).Origin;
        if (!TileObject.CanPlace(left + origin.X, top + origin.Y, type, 0, direction, out var placement,
                forcedRandom: variant) || !TileObject.Place(placement))
            ModContent.GetInstance<FracturedRefrain>().Logger.Warn($"Cannot place {typeof(T).Name} at {left}, {top}");
    }

    private static void FurnishRoom(int cell, List<int> links, bool treasure, bool exit)
    {
        Rectangle room = Room(cell);
        bool foyer = cell == Entrance || cell == Entrance + 1;
        bool left = cell == Entrance || !foyer && cell % 2 == 0;
        int wall = left ? room.Left + 1 : room.Right - 4;
        if (treasure || foyer || exit || cell % 3 == 0)
            Place<SketchChandelierTile>(wall, room.Top);
        Place<SketchPinboardTile>(wall, room.Top + 7, cell % 3);
        if (exit)
            return;

        // Keep the central six columns and every open side clear, even in through rooms.
        bool openLeft = links.Contains(cell - 1), openRight = links.Contains(cell + 1);
        if (treasure)
        {
            // Dead ends have at least one uninterrupted five-tile strip beside the shaft.
            Place<SketchBookcaseTile>(openLeft ? room.Right - 3 : room.Left, room.Bottom - 4);
            TreasureChest(openRight ? room.Left + 3 : room.Right - 5, room.Bottom - 1);
            if (!openLeft && !openRight)
                Place<SketchPaperDecorTile>(room.Left + 3, room.Bottom - 2, cell % 3);
            return;
        }

        if (openLeft && openRight)
            return;
        bool onLeft = !openLeft && (openRight || left);
        int edge = onLeft ? room.Left + 1 : room.Right - 5;
        if (foyer || cell % 3 == 1)
        {
            Place<SketchTableTile>(edge + (onLeft ? 0 : 1), room.Bottom - 2);
            Place<SketchChairTile>(edge + (onLeft ? 3 : 0), room.Bottom - 2, direction: onLeft ? -1 : 1);
        }
        else
            Place<SketchPaperDecorTile>(edge + 1, room.Bottom - 2, (cell / 3) % 3);
    }

    private static void TreasureChest(int left, int bottom)
    {
        int id = WorldGen.PlaceChest(left, bottom, (ushort)ModContent.TileType<SketchChestTile>());
        if (id < 0)
        {
            ModContent.GetInstance<FracturedRefrain>().Logger.Warn($"Cannot place sketch chest at {left}, {bottom}");
            return;
        }
        Chest chest = Main.chest[id];
        chest.item[0].SetDefaults(ItemID.Book);
        chest.item[0].stack = 3;
        chest.item[1].SetDefaults(ModContent.ItemType<ChewedPage>());
        chest.item[1].stack = 2;
        chest.item[2].SetDefaults(ModContent.ItemType<OrigamiCardstock>());
        chest.item[2].stack = 2;
    }

    private static void Gallery(int x, int top)
    {
        int floor = VaultBounds.Bottom - 2;
        for (int j = top; j < floor; j++)
        {
            int trim = (j - top) % 19 < 3 ? Eraser : Binding;
            Block(x - 80, j, trim);
            Block(x + 79, j, trim);
        }
        for (int i = x - 76; i < x + 80; i += 14)
            for (int j = top + 7; j < floor; j += 15)
                Block(i, j, Lamp);
        for (int level = 1; level <= 3; level++)
            for (int dx = -75; dx < 75; dx++)
                Block(x + dx, floor - 6 - level * 19, Ruler);
        Furniture(EaselOrigin.X, EaselOrigin.Y, 3, 4, ModContent.TileType<BlankEaselTile>());
    }

    private static void FurnishGallery(int x, int top, int arch)
    {
        Place<SketchChandelierTile>(arch - 8, top);
        Place<SketchChandelierTile>(arch + 6, top);
        foreach (int wall in new[] { x - 79, x + 76 })
        {
            for (int row = 0; row < 4; row++)
                Place<SketchPinboardTile>(wall, top + 11 + row * 19, row % 3);
            Place<SketchPaperDecorTile>(wall, VaultBounds.Bottom - 4, wall < x ? 0 : 2);
        }
    }
}
