using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class LateInvitation : ModItem
{
    public override string LocalizationCategory => "ClockworkRabbit.Items";

    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 26;
        Item.rare = ItemRarityID.Orange;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.consumable = false;
    }

    private static bool CanSummon(Player player)
    {
        // Match Player.UpdateBiomes without trusting the zone bits sent by the client.
        Point tile = player.Center.ToTileCoordinates();
        return player.active && !player.dead && !player.ghost && !player.CCed && !player.noItems &&
            NPC.downedBoss2 && ShatteredFirmamentSystem.InMainWorld && WorldGen.InWorld(tile.X, tile.Y) &&
            tile.Y > Main.worldSurface * 0.35f && tile.Y <= Main.worldSurface &&
            !NPC.AnyNPCs(ModContent.NPCType<ClockworkRabbitBoss>());
    }

    public override bool CanUseItem(Player player) => CanSummon(player);

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            PacketHandler.Request(PacketType.ClockworkRabbitSummon);
        return true;
    }

    internal static void TrySummon(Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient ||
            (Main.netMode == NetmodeID.Server && Netplay.Clients[player.whoAmI].State != 10) ||
            !CanSummon(player) || player.HeldItem.type != ModContent.ItemType<LateInvitation>())
            return;

        int side = player.direction;
        if (!WorldGen.InWorld((int)(player.Center.X / 16) + side * 16, (int)(player.Center.Y / 16), 12))
            side *= -1;
        Vector2 point = ClockworkRabbitBoss.FindLanding(player.Bottom + new Vector2(256 * side, 0));
        int slot = NPC.NewNPC(player.GetSource_ItemUse(player.HeldItem), (int)point.X,
            (int)point.Y, ModContent.NPCType<ClockworkRabbitBoss>(), Target: player.whoAmI);
        if (slot < Main.maxNPCs)
            Main.npc[slot].netUpdate = true;
    }

    public override void AddRecipes()
    {
        foreach (int bar in new[] { ItemID.DemoniteBar, ItemID.CrimtaneBar })
            CreateRecipe()
                .AddIngredient(ItemID.Silk, 5)
                .AddRecipeGroup(RecipeGroupID.IronBar, 4)
                .AddIngredient(bar, 2)
                .AddTile(TileID.WorkBenches)
                .AddCondition(Condition.DownedEowOrBoc)
                .Register();
    }
}
