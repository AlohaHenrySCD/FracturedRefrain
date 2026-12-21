using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Tiles;
using FracturedRefrain.Content.Walls;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.Systems;

internal static class GrandLibraryBuilder
{
    internal static Rectangle Site(int x, int y) => new(x - 82, y - 36, 164, 176);

    internal static bool CanClear(Rectangle site)
    {
        int freeChests = 0;
        foreach (Chest chest in Main.chest)
            if (chest == null && ++freeChests == 3)
                break;
        if (freeChests < 3)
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

    internal static void Build(int x, int y)
    {
        Hall(x, y);
        Vault(x);
        int shell = ModContent.TileType<NeutroniumTile>();
        // The shaft never narrows below the four moving columns.
        for (int i = x - 4; i < x + 4; i++)
            for (int j = y + 1; j <= VaultBounds.Top + 1; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                t.WallType = (ushort)ModContent.WallType<LibraryVaultWall>();
                if (i < x - 2 || i >= x + 2)
                    Block(i, j, shell);
                else if (i == x - 1)
                    Block(i, j, TileID.Rope);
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
                t.WallType = dx % 8 == 0 ? WallID.Planked : WallID.Wood;
                if (j == y || j == y - 28 || j == y - 20 || j == y - 10 ||
                    System.Math.Abs(dx) == 32 || j < y - 20 && j > y - 28 && dx % 16 == 0)
                    Block(i, j, j == y ? TileID.GrayBrick : TileID.WoodBlock);
            }
            for (int j = y + 1; j < y + 14 && !WorldGen.SolidTile(i, j); j++)
                Block(i, j, TileID.GrayBrick);
        }

        foreach (int side in new[] { -1, 1 })
        {
            int door = x + side * 32;
            for (int j = y - 3; j < y; j++)
                Main.tile[door, j].ClearTile();
            WorldGen.PlaceDoor(door, y - 2, TileID.ClosedDoor);
            for (int dx = 0; dx < 4; dx++)
                Block(x + side * (18 + dx), y - 10, TileID.Platforms);
            for (int j = y - 9; j < y; j++)
                Block(x + side * 20, j, TileID.Rope);
            for (int dx = 0; dx < 3; dx++)
                for (int level = 0; level < 2; level++)
                    Furniture(x + side * (24 + dx * 3) - 1, y - 4 - level * 4, 3, 4,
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
        foreach (int dx in new[] { -10, 0, 10, 26 })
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
    }

    private static void Vault(int x)
    {
        Rectangle v = VaultBounds;
        int shell = ModContent.TileType<NeutroniumTile>();
        int gallery = v.Top + 34;
        int floor = v.Bottom - 2;
        for (int i = v.Left; i < v.Right; i++)
            for (int j = v.Top; j < v.Bottom; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                t.WallType = (ushort)ModContent.WallType<LibraryVaultWall>();
                if (i < v.Left + 2 || i >= v.Right - 2 || j < v.Top + 2 || j >= floor)
                    Block(i, j, shell);
                else if (j < gallery && (i < x - 45 || i >= x + 45))
                    Block(i, j, TileID.GrayBrick);
                else if (j >= gallery - 2 && j < gallery && (i < x - 4 || i >= x + 4))
                    Block(i, j, TileID.WoodBlock);
            }

        for (int j = v.Top + 2; j < gallery + 10; j++)
            Block(x - 1, j, TileID.Rope);
        for (int dx = -42; dx <= 42; dx++)
        {
            if (dx is >= -3 and <= 3)
                continue;
            if ((dx + 43) % 19 < 12)
                Block(x + dx, gallery - 12, TileID.Platforms);
            if ((dx + 48) % 16 < 10)
                Block(x + dx, gallery - 22, TileID.Platforms);
        }
        foreach (int dx in new[] { -37, 33, 15 })
        {
            int id = WorldGen.PlaceChest(x + dx, gallery - 3);
            if (id < 0)
                continue;
            Chest chest = Main.chest[id];
            chest.item[0].SetDefaults(ItemID.Book);
            chest.item[0].stack = 3;
            chest.item[1].SetDefaults(ModContent.ItemType<ChewedPage>());
            chest.item[1].stack = 2;
        }
        foreach (int side in new[] { -1, 1 })
        {
            for (int dx = 0; dx < 2; dx++)
                Furniture(x + side * (23 + dx * 5) - 2, gallery - 6, 4, 4,
                    ModContent.TileType<LibraryLoreShelfTile>(), 54);
            for (int dx = 7; dx < 44; dx += 16)
            {
                Light(x + side * dx, gallery - 8);
                Light(x + side * dx, gallery - 26);
            }
            for (int dy = 7; dy < 90; dy += 19)
                Light(x + side * 78, floor - dy);
        }
        for (int level = 1; level <= 3; level++)
            for (int dx = -68; dx < 68; dx++)
                Block(x + dx, floor - 6 - level * 19, TileID.Platforms);
        Furniture(EaselOrigin.X, EaselOrigin.Y, 3, 4, ModContent.TileType<BlankEaselTile>());
    }
}
