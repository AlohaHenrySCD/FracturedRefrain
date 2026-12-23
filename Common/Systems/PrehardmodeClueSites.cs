using System;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

internal static class PrehardmodeClueSites
{
    private static Rectangle ReadingRoom
    {
        get
        {
            Rectangle hall = GrandLibraryWorldSystem.SurfaceBounds;
            return new Rectangle(hall.Left + 1, hall.Bottom - 10, hall.Width - 2, 9);
        }
    }

    private static bool IsShelf(int x, int y) =>
        WorldGen.InWorld(x, y, 1) && Main.tile[x, y].HasUnactuatedTile &&
        Main.tile[x, y].TileType == ModContent.TileType<LibraryLoreShelfTile>();

    internal static bool CanRead(Player player, int x, int y) =>
        GrandLibraryWorldSystem.HasLibrary && ReadingRoom.Contains(x, y) &&
        ReadingRoom.Contains(player.Center.ToTileCoordinates()) && IsShelf(x, y) &&
        player.IsInTileInteractionRange(x, y, new TileReachCheckSettings { OverrideXReach = 5, OverrideYReach = 4 });

    internal static bool HasShelf()
    {
        if (!GrandLibraryWorldSystem.HasLibrary)
            return false;
        Rectangle room = ReadingRoom;
        for (int x = room.Left; x < room.Right; x++)
            for (int y = room.Top; y < room.Bottom; y++)
                if (IsShelf(x, y))
                    return true;
        return false;
    }

    internal static bool WithGuide(Player player) =>
        player.HeldItem.type == ItemID.Book && player.HeldItem.stack > 0 &&
        (uint)player.talkNPC < Main.maxNPCs &&
        Main.npc[player.talkNPC] is { active: true, type: NPCID.Guide } guide &&
        player.WithinRange(guide.Center, 128f);

    internal static NPC ShimmerFer()
    {
        int index = NPC.FindFirstNPC(ModContent.NPCType<Fer>());
        if (index < 0)
            return null;
        NPC npc = Main.npc[index];
        return npc.IsShimmerVariant && npc.ModNPC is Fer { IsRetreating: false } ? npc : null;
    }

    internal static bool InDungeon(Player player)
    {
        Point p = player.Center.ToTileCoordinates();
        return player.Center.Y > Main.worldSurface * 16 && WorldGen.InWorld(p.X, p.Y, 1) &&
            Main.wallDungeon[Main.tile[p.X, p.Y].WallType] && HasDungeonBricks(p);
    }

    // Reproduce the vanilla biome check at this player, independent of the client's zone flags.
    private static bool HasDungeonBricks(Point p, bool requireWallInArea = false)
    {
        int left = p.X - Main.buffScanAreaWidth / 2, top = p.Y - Main.buffScanAreaHeight / 2;
        int right = Math.Min(Main.maxTilesX, left + Main.buffScanAreaWidth);
        int bottom = Math.Min(Main.maxTilesY, top + Main.buffScanAreaHeight);
        bool wall = !requireWallInArea;
        int count = 0;
        for (int x = Math.Max(0, left); x < right; x++)
            for (int y = Math.Max(0, top); y < bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                wall |= Main.wallDungeon[tile.WallType];
                if (tile.HasUnactuatedTile && Main.tileDungeon[tile.TileType])
                    count++;
                if (wall && count >= 250)
                    return true;
            }
        return false;
    }

    internal static bool AtEntrance(Point p) =>
        WorldGen.InWorld(Main.dungeonX, Main.dungeonY, 12) &&
        Math.Abs(p.X - Main.dungeonX) <= 12 && Math.Abs(p.Y - Main.dungeonY) <= 12;

    internal static bool EntranceDismantled()
    {
        // Inspect the underground approach. The surface gate alone may have been removed or preserved.
        int top = Math.Max(Main.dungeonY, (int)Main.worldSurface + 1);
        Point approach = new(Main.dungeonX, top + Main.buffScanAreaHeight / 2);
        return !HasDungeonBricks(approach, requireWallInArea: true);
    }
}
