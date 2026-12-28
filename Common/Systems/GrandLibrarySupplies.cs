using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.NPCs.Town;
using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed partial class GrandLibraryWorldSystem
{
    private bool stocked;

    private static bool TryShelf(Player player, Point tile, out Point spawn)
    {
        spawn = default;
        for (int x = tile.X - 5; x <= tile.X + 5; x++)
        for (int y = tile.Y - 5; y <= tile.Y + 5; y++)
        {
            if (!WorldGen.InWorld(x, y, 10))
                continue;
            Tile shelf = Main.tile[x, y];
            if (!LibraryBalance.CanUseShelf(HasLibrary, NPC.downedGolemBoss,
                shelf.HasUnactuatedTile && shelf.TileType == TileID.Bookcases,
                Vector2.DistanceSquared(player.Center, new Vector2(x * 16 + 8, y * 16 + 8))))
                continue;
            int cx = x - shelf.TileFrameX / 18 % 3 + 1;
            int cy = y - shelf.TileFrameY / 18 % 4 + 2;
            if (!LibraryBalance.SafeShelf(cx, cy, Main.maxTilesX, Main.maxTilesY))
                continue;
            spawn = new Point(cx * 16, cy * 16);
            return true;
        }
        return false;
    }

    // One pass per world. Closed chests sync their contents on the next open.
    private void RestockCores()
    {
        if (stocked || invalidStock != null || !NPC.downedGolemBoss || !ShatteredFirmamentSystem.InMainWorld)
            return;
        stocked = true;
        int remaining = 5;
        for (int i = 0; i < Main.maxChests && remaining > 0; i++)
        {
            Chest chest = Main.chest[i];
            if (chest == null || !VaultBounds.Contains(chest.x, chest.y) ||
                chest.y >= VaultBounds.Bottom - 94 || !WorldGen.InWorld(chest.x, chest.y) ||
                Main.tile[chest.x, chest.y].TileType != ModContent.TileType<SketchChestTile>())
                continue;
            remaining--;
            for (int slot = 0; slot < chest.item.Length; slot++)
            {
                if (!chest.item[slot].IsAir)
                    continue;
                chest.item[slot].SetDefaults(ModContent.ItemType<ForbiddenGraphiteCore>());
                int viewer = Chest.UsingChest(i);
                if (Main.netMode == NetmodeID.Server && viewer >= 0)
                    NetMessage.SendData(MessageID.SyncChestItem, viewer, -1, null, i, slot);
                break;
            }
        }
    }

    public override void AddRecipes()
    {
        Condition nearby = new(Language.GetText(TextKey + "ArchivistNearby"), () =>
        {
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.ModNPC is LibraryArchivistNPC && Main.LocalPlayer.WithinRange(npc.Center, 160))
                    return true;
            return false;
        });
        Recipe.Create(ModContent.ItemType<Hardmode.Wardrobe.LeadBookmark>()).AddIngredient<ChewedPage>(2)
            .AddIngredient<OrigamiCardstock>().AddCondition(Condition.Hardmode, nearby).DisableDecraft().Register();
        Recipe.Create(ModContent.ItemType<ForbiddenGraphiteCore>()).AddIngredient<ChewedPage>(3)
            .AddIngredient<OrigamiCardstock>(2).AddCondition(Condition.DownedGolem, nearby).Register();
    }
}
