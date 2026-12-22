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

public sealed partial class GrandLibraryWorldSystem : ModSystem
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
        LibraryShellIntact = shellDirty = false;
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
        tag["LibraryShellIntact"] = LibraryShellIntact;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        HasLibrary = tag.GetBool("HasLibrary");
        LibraryShellIntact = HasLibrary && (!tag.TryGet("LibraryShellIntact", out bool intact) || intact);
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
        writer.Write(LibraryShellIntact);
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
        LibraryShellIntact = reader.BaseStream.Position < reader.BaseStream.Length && reader.ReadBoolean();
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

    public static bool BuildGrandLibrary(int originTileX, int surfaceTileY, bool force = false)
    {
        if (!force && HasLibrary || Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        Rectangle site = GrandLibraryBuilder.Site(originTileX, surfaceTileY);
        int margin = force ? 10 : 52;
        if (!WorldGen.InWorld(site.Left, site.Top, margin) || !WorldGen.InWorld(site.Right, site.Bottom, margin) ||
            !force && !GrandLibraryBuilder.CanClear(site))
            return false;

        int x = originTileX, y = surfaceTileY;
        GrandLibraryBuilder.Maze maze = GrandLibraryBuilder.PlanMaze(x, y, force);
        if (maze == null)
            return false;
        if (force)
            ClearEntitiesIn(site);
        SurfaceBounds = new Rectangle(x - 32, y - 36, 65, 37);
        VaultBounds = new Rectangle(x - 82, y + 14, 164, 184);
        BookshelfOrigin = new Point16(x - 2, y - 4);
        EaselOrigin = new Point16(x - 1, VaultBounds.Bottom - 2 - 44 - 4);
        BookshelfOpen = false;
        GrandLibraryBuilder.Build(x, y, maze);
        HasLibrary = true;
        WorldGen.RangeFrame(site.Left, site.Top, site.Right - 1, site.Bottom - 1);
        shellDirty = false;
        LibraryShellIntact = ShellClosed();
        if (Main.netMode == NetmodeID.Server && !WorldGen.gen)
        {
            SendTiles(site);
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

    private static void ClearEntitiesIn(Rectangle area)
    {
        for (int id = 0; id < Main.maxChests; id++)
        {
            Chest chest = Main.chest[id];
            if (chest == null || !area.Intersects(new Rectangle(chest.x, chest.y, 2, 2)))
                continue;
            int cx = chest.x, cy = chest.y;
            foreach (Player p in Main.ActivePlayers)
                if (p.chest == id)
                    p.chest = -1;
            Main.chest[id] = null;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.ChestUpdates, -1, -1, null, 1, cx, cy, 0, id);
        }
        for (int id = 0; id < Sign.maxSigns; id++)
            if (Main.sign[id] is { } sign && area.Intersects(new Rectangle(sign.x, sign.y, 2, 2)))
                Main.sign[id] = null;
        List<Point16> remove = [];
        foreach (Point16 pos in TileEntity.ByPosition.Keys)
            if (area.Contains(pos.X, pos.Y))
                remove.Add(pos);
        foreach (Point16 pos in remove)
        {
            TileEntity entity;
            lock (TileEntity.EntityCreationLock)
            {
                if (!TileEntity.ByPosition.TryGetValue(pos, out entity))
                    continue;
                if (entity is ModTileEntity modEntity)
                    modEntity.OnKill();
                TileEntity.ByID.Remove(entity.ID);
                TileEntity.ByPosition.Remove(pos);
            }
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.TileEntitySharing, -1, -1, null, entity.ID);
        }
    }

    private static void SendTiles(Rectangle area)
    {
        // Leave room for frame, liquid and paint data within the packet size limit.
        area.Inflate(2, 2);
        int left = Math.Max(1, area.Left), top = Math.Max(1, area.Top);
        int right = Math.Min(Main.maxTilesX - 1, area.Right), bottom = Math.Min(Main.maxTilesY - 1, area.Bottom);
        for (int i = left; i < right; i += 48)
            for (int j = top; j < bottom; j += 48)
                NetMessage.SendTileSquare(-1, i, j, Math.Min(48, right - i), Math.Min(48, bottom - j));
    }

    internal static bool TryClear(Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.CCed ||
            player.noItems || player.HeldItem.type != ModContent.ItemType<GrandLibraryBuilderTool>())
            return false;
        if (!HasLibrary)
        {
            Tell(player, "None");
            return false;
        }

        Rectangle hall = new(SurfaceBounds.Left - 2, SurfaceBounds.Top, SurfaceBounds.Width + 4, SurfaceBounds.Height);
        Rectangle foundation = new(SurfaceBounds.Left, SurfaceBounds.Bottom, SurfaceBounds.Width,
            Math.Max(0, VaultBounds.Top - SurfaceBounds.Bottom));
        Rectangle[] parts = [hall, foundation, ShaftBounds, VaultBounds];
        foreach (Rectangle raw in parts)
        {
            if (raw.Width <= 0 || raw.Height <= 0)
                continue;
            int left = Math.Max(1, raw.Left), top = Math.Max(1, raw.Top);
            int right = Math.Min(Main.maxTilesX - 1, raw.Right), bottom = Math.Min(Main.maxTilesY - 1, raw.Bottom);
            if (right <= left || bottom <= top)
                continue;
            Rectangle part = new(left, top, right - left, bottom - top);
            ClearEntitiesIn(part);
            for (int i = part.Left; i < part.Right; i++)
                for (int j = part.Top; j < part.Bottom; j++)
                    Main.tile[i, j].ClearEverything();
        }

        HasLibrary = BookshelfOpen = false;
        LibraryShellIntact = shellDirty = false;
        SurfaceBounds = VaultBounds = Rectangle.Empty;
        BookshelfOrigin = EaselOrigin = default;
        foreach (Rectangle raw in parts)
        {
            if (raw.Width <= 0 || raw.Height <= 0)
                continue;
            int left = Math.Max(1, raw.Left), top = Math.Max(1, raw.Top);
            int right = Math.Min(Main.maxTilesX - 1, raw.Right), bottom = Math.Min(Main.maxTilesY - 1, raw.Bottom);
            if (right <= left || bottom <= top)
                continue;
            Rectangle part = new(left, top, right - left, bottom - top);
            WorldGen.RangeFrame(part.Left, part.Top, part.Right - 1, part.Bottom - 1);
            if (Main.netMode == NetmodeID.Server)
                SendTiles(part);
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        Tell(player, "Cleared");
        return true;
    }

    internal static bool TryBuild(Player player, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.CCed ||
            player.noItems || player.HeldItem.type != ModContent.ItemType<GrandLibraryBuilderTool>())
            return false;
        bool success = BuildGrandLibrary(x, y, force: true);
        Tell(player, success ? "Built" : "Blocked");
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
