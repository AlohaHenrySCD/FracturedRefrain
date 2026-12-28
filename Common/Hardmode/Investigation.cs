using System;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.NPCs.Town;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.Hardmode;

public sealed class Witnesses : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot loot)
    {
        switch (npc.ModNPC)
        {
            case Puff.PuffCaptain:
                WorkshopLoot.Personal<SignedBall>(loot);
                break;
            case Engineer.ChiefEngineer:
                WorkshopLoot.Personal<WorkOrder>(loot);
                WorkshopLoot.Personal<SurveyLens>(loot);
                WorkshopLoot.Personal<RepairProbe>(loot);
                break;
            case BlankNotebookBoss:
                WorkshopLoot.Personal<UnfinishedPortrait>(loot);
                break;
        }
    }

    public override void OnKill(NPC npc)
    {
        switch (npc.ModNPC)
        {
            case Puff.PuffCaptain: Expedition.Mark(Record.Captain); break;
            case Engineer.ChiefEngineer: Expedition.Mark(Record.Engineer); break;
            case BlankNotebookBoss: Expedition.Mark(Record.Notebook); break;
        }
    }

    public override void GetChat(NPC npc, ref string chat)
    {
        if (Main.netMode == NetmodeID.Server || !Main.hardMode || !ShatteredFirmamentSystem.InMainWorld) return;
        Player p = Main.LocalPlayer;
        ModItem held = p.HeldItem.ModItem;
        if (npc.ModNPC is Fer { IsRetreating: false })
        {
            if (held is ReaderIndex && !Expedition.Has(Record.Watch))
                chat = Language.GetTextValue(Expedition.WatchLine);
            else if (Expedition.Has(Record.Reader) && ExpeditionRules.ShowCard(Expedition.CardReactionSeen,
                held is BarnabyCard or ReaderIndex, Expedition.Carries<BarnabyCard>(p)))
            {
                chat = Language.GetTextValue(Expedition.Prefix + "Fer");
                Expedition.CardReactionSeen = true;
            }
        }
        if (npc.ModNPC is LibraryArchivistNPC && IsReaderClue(held))
            chat = Language.GetTextValue(Expedition.Prefix + Expedition.ReaderHint(p));
    }

    private static bool IsReaderClue(ModItem held) =>
        held is ReaderIndex or UnfinishedPortrait or OldAdmission or SignedBall or BarnabyCard;

    // Resolve the held item before the Guide appends his investigation aside.
    internal static void ApplyGuideHint(ref string chat)
    {
        if (!Main.hardMode || !ShatteredFirmamentSystem.InMainWorld) return;
        Player p = Main.LocalPlayer;
        ModItem held = p.HeldItem.ModItem;
        if (!HasLibrary && IsReaderClue(held))
            chat = Language.GetTextValue(Expedition.Prefix + Expedition.ReaderHint(p));
        else if (held is SurveyLens or WorkOrder or RepairProbe or SkyOptic)
            chat = Language.GetTextValue(Expedition.Prefix + Expedition.RepairHint(p));
    }
}

public sealed class ArchiveComputer : GlobalTile
{
    public override void RightClick(int i, int j, int type)
    {
        if (type == ModContent.TileType<LibraryComputerTile>() && Main.hardMode && Main.netMode != NetmodeID.Server)
            Expedition.Request(ExpeditionAction.Archives, 0, i, j);
    }
}

internal static class TicketPuzzle
{
    internal static byte Rotation { get; private set; }
    internal static int Stamp => (int)((uint)Main.worldID % 4);
    internal static void Reset() => Rotation = 0;
    internal static void Turn(bool reverse = false) => Rotation = (byte)((Rotation + (reverse ? 3 : 1)) % 4);
}

public sealed partial class Expedition
{
    internal const string WatchLine = "Mods.FracturedRefrain.NPCs.Fer.Dialogue.PostWallOfFlesh_2";
    private int watchDelay;

    internal static bool Carries<T>(Player player) where T : ModItem
    {
        if (player.HeldItem.ModItem is T || player.HasItem(ModContent.ItemType<T>())) return true;
        for (int slot = 3; slot < 10; slot++)
            if (player.IsItemSlotUnlockedAndUsable(slot) && player.armor[slot].ModItem is T) return true;
        return false;
    }

    // Check the authoritative inventory, including old characters and delayed pickup sync.
    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Main.hardMode || !ShatteredFirmamentSystem.InMainWorld) return;
        foreach (Player p in Main.ActivePlayers)
        {
            if (Main.netMode == NetmodeID.Server && !Connected(p.whoAmI)) continue;
            if (!Has(Record.Ticket) && Has(Record.Captain) && p.HasItem(ModContent.ItemType<OldAdmission>()))
            {
                Mark(Record.Ticket);
                Tell(p, "TicketSeen");
            }
            if (!Has(Record.Needle) && Has(Record.Order) && p.HasItem(ModContent.ItemType<Foundry.OldNeedle>()))
            {
                Mark(Record.Needle);
                Tell(p, "NeedleSeen");
            }
        }
    }

    // GetChat can run before vanilla sends the talkNPC change. Wait for the line to be on screen.
    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server) return;
        int slot = Main.LocalPlayer.talkNPC;
        if (Main.gameMenu || !Main.hardMode || Has(Record.Watch) || slot < 0 || slot >= Main.maxNPCs ||
            Main.npc[slot].ModNPC is not Fer || Main.npcChatText != Language.GetTextValue(WatchLine))
        {
            watchDelay = 0;
            return;
        }
        if (++watchDelay is 6 or 30)
            Request(ExpeditionAction.Watch, (byte)slot);
    }

    // World-specific coordinates measured from the top left in tiles, safely below the sky transition.
    internal static int SiteX => Main.maxTilesX / 3 + (int)((uint)Main.worldID % (Main.maxTilesX / 3));
    internal static int SiteY => Math.Max(80, (int)(Main.worldSurface * .37));
    internal static bool AtSeam(int x, int y) => Math.Abs(x - SiteX) <= 12 && Math.Abs(y - SiteY) <= 10;
    public static bool PatchEndingUnlocked => Has(Record.Patch);
    public static bool FoundryEpilogueUnlocked => Has(Record.Patch | Record.Order | Record.Doll | Record.Needle | Record.Patrol);

    private static void Survey(Player player, bool focus)
    {
        var pos = player.Center.ToTileCoordinates();
        if (!Has(Record.Engineer)) { Tell(player, "NeedOrder"); return; }
        if (player.ZoneBeach)
        {
            bool west = pos.X < Main.maxTilesX / 2;
            Mark(west ? Record.West : Record.East);
            Tell(player, west ? "West" : "East", west ? SiteX : SiteY);
            return;
        }

        if (!Has(Record.West | Record.East)) { Tell(player, RepairHint(player)); return; }
        if (!AtSeam(pos.X, pos.Y))
        {
            Tell(player, "Navigate", pos.X, pos.Y, SiteX, SiteY);
            return;
        }
        if (!Has(Record.Seam)) { Tell(player, "Power"); return; }
        if (!focus)
        {
            Tell(player, "Seam");
            if (!player.HasItem(ModContent.ItemType<SkyOptic>())) Tell(player, "CopyOptic");
            return;
        }
        if (!Has(Record.Reader) || !Carries<BarnabyCard>(player))
        {
            Tell(player, "Loose");
            return;
        }
        Mark(Record.Patch);
        Tell(player, "Patch");
    }

    internal static string RepairHint(Player p)
    {
        if (!Has(Record.Engineer)) return "NeedOrder";
        if (!Has(Record.West | Record.East))
        {
            if (!p.HasItem(ModContent.ItemType<SurveyLens>()) && p.HeldItem.ModItem is not SkyOptic) return "CopyLens";
            return Has(Record.West) ? "NeedEast" : Has(Record.East) ? "NeedWest" : "Guide";
        }
        if (!Has(Record.Seam)) return p.HasItem(ModContent.ItemType<RepairProbe>()) ? "Site" : "CopyProbe";
        if (Has(Record.Patch)) return "MendedCloth";
        if (!p.HasItem(ModContent.ItemType<SkyOptic>())) return "CopyOptic";
        if (!Has(Record.Reader)) return "Loose";
        return Carries<BarnabyCard>(p) ? "Focus" : "CopyCard";
    }

    private static bool CanReadPortrait => Has(Record.Notebook) || !HasLibrary || DownedBlankNotebook;
    // Crafting adjacency also includes paper furniture. Only these shelves hold lending records.
    private static bool IsReadingShelf(int type) => type == TileID.Bookcases || type == ModContent.TileType<LibraryLoreShelfTile>();
    internal static bool IsDesk(int type) => type == TileID.Tables || type == ModContent.TileType<SketchTableTile>();
    internal static bool CanOverlay(Player p) => ShatteredFirmamentSystem.InMainWorld && Main.hardMode &&
        NPC.downedGolemBoss && CanReadPortrait && Has(Record.Archive | Record.Captain) &&
        p.HeldItem.ModItem is UnfinishedPortrait && p.HasItem(ModContent.ItemType<OldAdmission>());

    internal static string ReaderHint(Player p)
    {
        if (Has(Record.Reader))
            return Carries<BarnabyCard>(p) ? "ShowFer" : "CopyCard";
        if (!Has(Record.Archive)) return HasLibrary ? "Start" : "NoLibrary";
        if (!Has(Record.Message))
        {
            if (!Has(Record.Captain)) return "NeedCaptain";
            if (!p.HasItem(ModContent.ItemType<OldAdmission>()))
                return p.HasItem(ModContent.ItemType<SignedBall>()) ? "Shimmer" : "Missing";
        }
        if (!NPC.downedGolemBoss) return "NeedGolem";
        if (!CanReadPortrait) return "NeedNotebook";
        if (!p.HasItem(ModContent.ItemType<UnfinishedPortrait>()))
            return Has(Record.Notebook) ? "CopyPage" : "RestorePage";
        if (Has(Record.Message)) return HasLibrary ? "Behind" : "LostShelf";
        return "Archivist";
    }

    private static bool HasOriginalShelf()
    {
        if (!HasLibrary) return false;
        int type = ModContent.TileType<SlidingBookshelfTile>();
        for (int x = BookshelfOrigin.X; x < BookshelfOrigin.X + 4; x++)
            for (int y = BookshelfOrigin.Y; y < BookshelfOrigin.Y + 5; y++)
                if (!WorldGen.InWorld(x, y, 5) || !Main.tile[x, y].HasTile || Main.tile[x, y].TileType != type)
                    return false;
        return true;
    }

    private static partial void Investigate(Player player, ExpeditionAction action, byte data, int x, int y)
    {
        ModItem held = player.HeldItem.ModItem;
        if (action == ExpeditionAction.Watch)
        {
            if (x != 0 || y != 0 || data >= Main.maxNPCs || player.talkNPC != data) return;
            NPC npc = Main.npc[data];
            if (npc.active && npc.life > 0 && npc.ModNPC is Fer { IsRetreating: false } &&
                player.Distance(npc.Center) <= 144)
                Mark(Record.Watch);
            return;
        }
        if (action == ExpeditionAction.Survey && data == 1)
        {
            if (!InReach(player, x, y)) return;
            Tile relay = Main.tile[x, y];
            if (!relay.HasTile || relay.TileType != ModContent.TileType<SurveyRelay>()) return;
            SurveyRelay.Power(x, y);
            Tell(player, !AtSeam(x, y) ? "Misplaced" : Has(Record.Seam) ? "Powered" : RepairHint(player));
            return;
        }
        if (action == ExpeditionAction.Overlay ? data >= 4 : data != 0) return;
        if (action == ExpeditionAction.Ticket)
        {
            if (x != 0 || y != 0 || held is not OldAdmission) return;
            if (!Has(Record.Captain)) { Tell(player, "NeedCaptain"); return; }
            Mark(Record.Ticket);
            Tell(player, "Ticket");
            return;
        }
        if (action == ExpeditionAction.Register)
        {
            if (x != 0 || y != 0 || held is not Foundry.OldNeedle || !Has(Record.Order)) return;
            Mark(Record.Needle);
            Tell(player, "MendNeedle");
            return;
        }
        if (action is ExpeditionAction.Survey or ExpeditionAction.Inspect)
        {
            if (x == 0 && y == 0 && (action == ExpeditionAction.Survey && held is SurveyLens ||
                action == ExpeditionAction.Inspect && held is SkyOptic))
                Survey(player, held is SkyOptic);
            return;
        }
        if (!InReach(player, x, y)) { Tell(player, "Reach"); return; }
        Tile tile = Main.tile[x, y];
        if (!tile.HasTile && action != ExpeditionAction.Card) { Tell(player, "Reach"); return; }
        int type = tile.TileType;
        if (action == ExpeditionAction.Archives)
        {
            if (type != ModContent.TileType<LibraryComputerTile>() && (held is not ReaderIndex || !IsReadingShelf(type)))
            {
                Tell(player, "Start");
                return;
            }
            Mark(Record.Archive);
            Tell(player, "Archive");
            return;
        }
        if (held is not UnfinishedPortrait) return;
        if (!NPC.downedGolemBoss) { Tell(player, "NeedGolem"); return; }
        if (!CanReadPortrait) { Tell(player, "NeedNotebook"); return; }
        if (action == ExpeditionAction.Overlay)
        {
            if (!IsDesk(type)) { Tell(player, "Desk"); return; }
            if (!CanOverlay(player)) { Tell(player, ReaderHint(player)); return; }
            if (data != TicketPuzzle.Stamp)
            {
                Mark(Record.Ticket);
                Tell(player, "Align");
                return;
            }
            Mark(Record.Ticket | Record.Message);
            bool intact = HasOriginalShelf();
            Tell(player, intact ? "Message" : "Moved");
            if (intact) Tell(player, "Behind");
            return;
        }
        if (action != ExpeditionAction.Card || !Has(Record.Message)) return;
        bool original = HasOriginalShelf();
        Rectangle entrance = new(BookshelfOrigin.X - 3, BookshelfOrigin.Y - 1, 10, 13);
        bool correct = original
            ? BookshelfOpen && entrance.Contains(x, y) && entrance.Contains(player.Center.ToTileCoordinates())
            : tile.HasTile && IsReadingShelf(type);
        if (!correct) { Tell(player, original ? "Behind" : "LostShelf"); return; }
        Mark(Record.Reader);
        Tell(player, "Borrower");
        Tell(player, ReaderHint(player));
    }
}
