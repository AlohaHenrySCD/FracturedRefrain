using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using FracturedRefrain.Content.Items.Consumables;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.NPCs.Town;
using FracturedRefrain.Content.Tiles;
using FracturedRefrain.Content.Walls;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace FracturedRefrain.Common.Systems;

public sealed class GrandLibraryWorldSystem : ModSystem
{
    public static bool DownedBlankNotebook { get; private set; }
    public static bool HasLibrary { get; private set; }
    public static Rectangle SurfaceBounds { get; private set; }
    public static Rectangle VaultBounds { get; private set; }
    public static Point16 BookshelfOrigin { get; private set; }
    public static Point16 EaselOrigin { get; private set; }
    public static bool BookshelfOpen { get; private set; }
    internal static Point16 InsideSwitch => new(BookshelfOrigin.X + 3, VaultBounds.Top + 3);
    internal const string TextKey = "Mods.FracturedRefrain.Common.Library.";
    private int housingTimer;

    public override void ClearWorld()
    {
        HasLibrary = BookshelfOpen = DownedBlankNotebook = false;
        SurfaceBounds = VaultBounds = Rectangle.Empty;
        BookshelfOrigin = EaselOrigin = default;
        housingTimer = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!HasLibrary)
            return;
        tag["HasLibrary"] = true;
        tag["SurfaceBounds"] = SurfaceBounds;
        tag["VaultBounds"] = VaultBounds;
        tag["BookshelfOrigin"] = BookshelfOrigin;
        tag["EaselOrigin"] = EaselOrigin;
        tag["BookshelfOpen"] = BookshelfOpen;
        tag["DownedBlankNotebook"] = DownedBlankNotebook;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        HasLibrary = tag.GetBool("HasLibrary");
        if (!HasLibrary)
            return;
        SurfaceBounds = tag.Get<Rectangle>("SurfaceBounds");
        VaultBounds = tag.Get<Rectangle>("VaultBounds");
        BookshelfOrigin = tag.Get<Point16>("BookshelfOrigin");
        EaselOrigin = tag.Get<Point16>("EaselOrigin");
        BookshelfOpen = tag.GetBool("BookshelfOpen");
        DownedBlankNotebook = tag.GetBool("DownedBlankNotebook");
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(HasLibrary);
        if (!HasLibrary)
            return;
        void WriteBounds(Rectangle bounds)
        {
            writer.Write((short)bounds.X);
            writer.Write((short)bounds.Y);
            writer.Write((short)bounds.Width);
            writer.Write((short)bounds.Height);
        }
        WriteBounds(SurfaceBounds);
        WriteBounds(VaultBounds);
        writer.Write(BookshelfOrigin.X);
        writer.Write(BookshelfOrigin.Y);
        writer.Write(EaselOrigin.X);
        writer.Write(EaselOrigin.Y);
        writer.Write(BookshelfOpen);
        writer.Write(DownedBlankNotebook);
    }

    public override void NetReceive(BinaryReader reader)
    {
        HasLibrary = reader.ReadBoolean();
        if (!HasLibrary)
        {
            ClearWorld();
            return;
        }
        Rectangle ReadBounds() => new(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
        SurfaceBounds = ReadBounds();
        VaultBounds = ReadBounds();
        BookshelfOrigin = new Point16(reader.ReadInt16(), reader.ReadInt16());
        EaselOrigin = new Point16(reader.ReadInt16(), reader.ReadInt16());
        BookshelfOpen = reader.ReadBoolean();
        DownedBlankNotebook = reader.ReadBoolean();
    }

    internal static Rectangle ShaftBounds => HasLibrary
        ? new Rectangle(BookshelfOrigin.X - 3, BookshelfOrigin.Y + 5, 10,
            Math.Max(0, VaultBounds.Top - (BookshelfOrigin.Y + 5) + 2))
        : Rectangle.Empty;

    public static bool InVault(Point p) => VaultBounds.Contains(p) || ShaftBounds.Contains(p) ||
        WorldGen.InWorld(p.X, p.Y) && IsVaultWall(Main.tile[p.X, p.Y].WallType);

    internal static bool IsVaultWall(ushort wall) =>
        wall == ModContent.WallType<LibraryVaultWall>() || wall == ModContent.WallType<LinedNotebookWall>();

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        int index = tasks.FindIndex(task => task.Name == "Tile Cleanup");
        if (index >= 0)
            tasks.Insert(index + 1, new PassLegacy("Grand Library", (progress, _) =>
            {
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    return;
                progress.Message = Language.GetTextValue(TextKey + "Generation");
                if (!TryGenerate(12, 46, 140) && !TryGenerate(24, 46, 260) && !TryGenerate(32, 46, Main.maxTilesX / 3))
                    Mod.Logger.Warn("No unobstructed forest site for the Grand Library.");
            }));
    }

    private static bool TryGenerate(int relief, int minDistance, int maxDistance)
    {
        // Search outward from spawn so the library sits right near spawn without overlapping it.
        int firstSide = WorldGen.genRand.NextBool() ? 1 : -1;
        int minX = Math.Max(140, Main.spawnTileX - maxDistance);
        int maxX = Math.Min(Main.maxTilesX - 140, Main.spawnTileX + maxDistance);
        for (int distance = minDistance; distance <= maxDistance; distance += 4)
        {
            for (int step = 0; step < 2; step++)
            {
                int x = Main.spawnTileX + (step == 0 ? firstSide : -firstSide) * distance;
                if (x < minX || x > maxX || Math.Abs(x - Main.dungeonX) < 260 ||
                    Math.Abs(x - GenVars.shimmerPosition.X) < 200)
                    continue;

                int y = ForestFloor(x);
                if (y < 60 || Math.Abs(ForestFloor(x - 30) - y) > relief || Math.Abs(ForestFloor(x + 30) - y) > relief)
                    continue;
                if (distance <= 84 && y + 14 <= Main.spawnTileY + 4)
                    continue;
                Rectangle site = GrandLibraryBuilder.Site(x, y);
                if (!GenVars.structures.CanPlace(site, 3) || !BuildGrandLibrary(x, y))
                    continue;
                GenVars.structures.AddProtectedStructure(site, 3);
                return true;
            }
        }
        return false;
    }

    private static int ForestFloor(int x)
    {
        for (int y = (int)Main.worldSurface / 2; y <= Main.worldSurface + 8; y++)
        {
            Tile t = Main.tile[x, y];
            if (t.LiquidAmount > 0)
                return -1;
            if (t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])
                return t.TileType is TileID.Grass or TileID.Dirt ? y : -1;
        }
        return -1;
    }

    public static bool BuildGrandLibrary(int originTileX, int surfaceTileY)
    {
        if (HasLibrary || Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        Rectangle site = GrandLibraryBuilder.Site(originTileX, surfaceTileY);
        if (!WorldGen.InWorld(site.Left, site.Top, 52) || !WorldGen.InWorld(site.Right, site.Bottom, 52) ||
            !GrandLibraryBuilder.CanClear(site))
            return false;

        int x = originTileX, y = surfaceTileY;
        GrandLibraryBuilder.Maze maze = GrandLibraryBuilder.PlanMaze(x, y);
        if (maze == null)
            return false;
        SurfaceBounds = new Rectangle(x - 32, y - 36, 65, 37);
        VaultBounds = new Rectangle(x - 82, y + 14, 164, 184);
        BookshelfOrigin = new Point16(x - 2, y - 4);
        EaselOrigin = new Point16(x - 1, VaultBounds.Bottom - 2 - 44 - 4);
        BookshelfOpen = false;
        GrandLibraryBuilder.Build(x, y, maze);
        HasLibrary = true;
        WorldGen.RangeFrame(site.Left, site.Top, site.Right - 1, site.Bottom - 1);
        if (Main.netMode == NetmodeID.Server && !WorldGen.gen)
        {
            // Leave room for frame, liquid and paint data within the packet size limit.
            site.Inflate(2, 2);
            for (int i = site.Left; i < site.Right; i += 48)
                for (int j = site.Top; j < site.Bottom; j += 48)
                    NetMessage.SendTileSquare(-1, i, j, Math.Min(48, site.Right - i), Math.Min(48, site.Bottom - j));
            // Action 100 includes the mod tile ID. PlaceChestDirect expects the lower left.
            for (int id = 0; id < Main.maxChests; id++)
            {
                Chest chest = Main.chest[id];
                if (chest != null && VaultBounds.Contains(chest.x, chest.y))
                    NetMessage.SendData(MessageID.ChestUpdates, number: 100, number2: chest.x, number3: chest.y + 1,
                        number4: 0, number5: id, number6: ModContent.TileType<SketchChestTile>());
            }
            NetMessage.SendData(MessageID.WorldData);
        }
        return true;
    }

    internal static bool TryBuild(Player player, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.CCed ||
            player.noItems || player.HeldItem.type != ModContent.ItemType<GrandLibraryBuilderTool>())
            return false;
        bool success = BuildGrandLibrary(x, y);
        Tell(player, success ? "Built" : HasLibrary ? "Exists" : "Blocked");
        return success;
    }

    internal static void Toggle(Player player, int x, int y)
    {
        if (!HasLibrary || Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead ||
            player.CCed || player.noItems || !WorldGen.InWorld(x, y, 1) ||
            !player.IsInTileInteractionRange(x, y, new TileReachCheckSettings { OverrideXReach = 5, OverrideYReach = 4 }))
            return;
        Rectangle shelf = new(BookshelfOrigin.X, BookshelfOrigin.Y, 4, 5);
        if (!shelf.Contains(x, y) && (x != InsideSwitch.X || y != InsideSwitch.Y))
            return;
        static bool IsShelf(int i, int j) => Main.tile[i, j].HasTile &&
            Main.tile[i, j].TileType == ModContent.TileType<SlidingBookshelfTile>();
        if (!IsShelf(x, y))
            return;
        if (!Main.hardMode)
        {
            Tell(player, "Locked");
            return;
        }
        if (BookshelfOpen)
        {
            Rectangle door = new(shelf.X * 16, shelf.Y * 16, 64, 80);
            foreach (Player other in Main.ActivePlayers)
                if (!other.dead && door.Intersects(other.Hitbox))
                    return;
        }
        BookshelfOpen = !BookshelfOpen;
        for (int i = shelf.Left; i < shelf.Right; i++)
            for (int j = shelf.Top; j < shelf.Bottom; j++)
                if (IsShelf(i, j))
                {
                    Tile tile = Main.tile[i, j];
                    tile.IsActuated = BookshelfOpen;
                }
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendTileSquare(-1, shelf.X, shelf.Y, shelf.Width, shelf.Height);
            NetMessage.SendData(MessageID.WorldData);
        }
    }

    internal static void Tell(Player player, string key)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(TextKey + key), Color.Wheat, player.whoAmI);
        else if (player.whoAmI == Main.myPlayer)
            Main.NewText(Language.GetTextValue(TextKey + key), Color.Wheat);
    }

    public static bool TrySummonBlankNotebook(Player player)
    {
        if (!player.active || player.dead || player.CCed || player.noItems ||
            player.HeldItem.type != ModContent.ItemType<BlankSketchbook>())
            return false;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            PacketHandler.Request(PacketType.BlankNotebookSummon);
            return true;
        }

        int type = ModContent.NPCType<BlankNotebookBoss>();
        if (!NPC.downedGolemBoss)
            Tell(player, "Sealed");
        else if (!HasLibrary || !VaultBounds.Contains(player.Center.ToTileCoordinates()))
            Tell(player, "Outside");
        else if (player.Center.ToTileCoordinates().Y < VaultBounds.Bottom - 94)
            Tell(player, "FindGallery");
        else if (NPC.AnyNPCs(type))
            Tell(player, "Blank");
        else
        {
            int index = NPC.NewNPC(player.GetSource_ItemUse(player.HeldItem), EaselOrigin.X * 16 + 24,
                EaselOrigin.Y * 16 - 32, type, Target: player.whoAmI);
            if (index < Main.maxNPCs)
            {
                Main.npc[index].netUpdate = true;
                return true;
            }
        }
        return false;
    }

    internal static void MarkNotebookDowned()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || DownedBlankNotebook)
            return;
        DownedBlankNotebook = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void PostUpdateWorld()
    {
        if (!HasLibrary || Main.netMode == NetmodeID.MultiplayerClient || ++housingTimer < 600)
            return;
        housingTimer = 0;
        int guide = NPC.FindFirstNPC(NPCID.Guide);
        if (guide >= 0 && Main.npc[guide].homeless)
            OfferRoom(NPCID.Guide, guide, 3);

        int type = ModContent.NPCType<LibraryArchivistNPC>();
        if (Main.dayTime && !NPC.AnyNPCs(type))
            for (int room = 0; room < 3; room++)
                if (OfferRoom(type, -1, room))
                    break;
    }

    private static bool OfferRoom(int type, int index, int room)
    {
        if (WorldGen.TownManager.HasRoomQuick(type))
            return false;
        Rectangle area = new(SurfaceBounds.Left + 16 * room, SurfaceBounds.Bottom - 29, 16, 9);
        // Respect manual reservations, including those of temporarily absent NPCs.
        for (int id = 0; id < NPCLoader.NPCCount; id++)
            if (WorldGen.TownManager.HasRoom(id, out Point position) && area.Contains(position))
                return false;
        if (!WorldGen.StartRoomCheck(area.Center.X, area.Center.Y) || !WorldGen.RoomNeeds(type))
            return false;
        for (int i = 0; i < WorldGen.numRoomTiles; i++)
        {
            Tile t = Main.tile[WorldGen.roomX[i], WorldGen.roomY[i]];
            if (t.HasTile && t.TileType is TileID.StinkbugHousingBlocker or TileID.StinkbugHousingBlockerEcho)
                return false;
        }
        WorldGen.ScoreRoom(index, type);
        int x = WorldGen.bestX, y = WorldGen.bestY;
        if (WorldGen.hiScore <= 0 || !area.Contains(x, y))
            return false;
        if (index < 0)
        {
            index = NPC.NewNPC(Entity.GetSource_TownSpawn(), x * 16 + 8, y * 16, type);
            if (index >= Main.maxNPCs)
                return false;
            Main.townNPCCanSpawn[type] = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, index);
        }
        NPC npc = Main.npc[index];
        npc.UpdateHomeTileState(false, x, y);
        npc.netUpdate = true;
        return true;
    }
}
