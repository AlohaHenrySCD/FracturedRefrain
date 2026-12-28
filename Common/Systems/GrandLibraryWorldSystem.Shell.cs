using System;
using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed partial class GrandLibraryWorldSystem
{
    // Preserve the existing save and WorldData bit for previously dismantled halls.
    public static bool LibraryShellIntact { get; private set; }

    internal static bool HallWall(int i, int j)
    {
        if (!HasLibrary || !SurfaceBounds.Contains(i, j))
            return false;
        int dx = i - SurfaceBounds.Center.X;
        return Math.Abs(dx) < 32 && j > SurfaceBounds.Top + Math.Abs(dx) / 4 &&
            (j < SurfaceBounds.Bottom - 1 || dx is >= -2 and <= 1);
    }

    // Mirror GrandLibraryBuilder.Hall. Empty floor space stays editable, even for
    // a player-built table, wood block or platform made of the same material.
    internal static bool HallTile(int i, int j, int type)
    {
        if (!HasLibrary || j < SurfaceBounds.Top || j >= VaultBounds.Top)
            return false;
        int x = i - SurfaceBounds.Center.X, d = Math.Abs(x);
        int h = SurfaceBounds.Bottom - 1 - j;
        if (d > 34)
            return false;
        if (h < 0)
            return d <= 32 && type == TileID.GrayBrick && !ShaftBounds.Contains(i, j);

        int roof = 36 - d / 4;
        if (h > roof)
            return false;
        if (h == 0)
            return x is >= -2 and <= 1 ? TileLoader.GetTile(type) is SlidingBookshelfTile : type == TileID.GrayBrick;
        if (h is >= 1 and <= 3 && d is >= 31 and <= 33 && type == TileID.OpenDoor)
            return true;
        if (d == 32 && h <= 3)
            return type == TileID.ClosedDoor;

        // The builder overlays wood framing on the lower edges of the brick roof.
        int room = (x + 32) % 16;
        if (d <= 32 && (d == 32 || h is 10 or 20 or 28 || h is > 20 and < 28 && x % 16 == 0 ||
            h == 1 && x is >= -14 and <= -7))
        {
            bool platform = h == 10 && d is >= 18 and <= 21 || h == 20 && room is >= 10 and <= 13;
            return type == (platform ? TileID.Platforms : TileID.WoodBlock);
        }
        if (h == roof || h == roof - 1 && h >= 28)
            return type == TileID.GrayBrick;
        if (d > 32)
            return false;

        return type switch
        {
            TileID.Rope => h <= 9 && d == 20 || h is >= 15 and <= 19 && room == 12,
            TileID.Books => x == -12 && h == 2,
            TileID.Bookcases => x is >= 10 and <= 12 && h <= 4,
            TileID.Fireplace => x is >= -28 and <= -26 && h is 11 or 12,
            TileID.Benches => x is >= -24 and <= -22 && h is 11 or 12,
            TileID.Tables => h is 21 or 22 && room is >= 3 and <= 5 ||
                h is 11 or 12 && (Math.Abs(x) <= 1 || Math.Abs(x - 10) <= 1 || Math.Abs(x - 26) <= 1),
            TileID.Chairs => h is 21 or 22 && room == 6 || h is 11 or 12 && x is -2 or 8 or 24,
            TileID.Torches => h == 6 && d is 5 or 16 || h == 16 && d is 15 or 28 || h == 25 && room == 4,
            TileID.MarbleBlock or TileID.Platforms => h is 11 or 12 && x is >= -12 and <= -8 ||
                h is >= 14 and <= 16 && x is >= -10 and <= -6 &&
                Main.tile[SurfaceBounds.Center.X - 10, SurfaceBounds.Bottom - 17] is { HasTile: true, TileType: TileID.MarbleBlock },
            _ => TileLoader.GetTile(type) is LibraryLoreShelfTile or LibraryComputerTile or WashbasinNoteTile or SlidingBookshelfTile
        };
    }
}
