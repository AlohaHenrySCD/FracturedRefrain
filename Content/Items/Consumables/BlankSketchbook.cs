using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Materials;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class BlankSketchbook : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 30;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 40;
        Item.rare = ItemRarityID.Yellow;
        Item.consumable = false;
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return null;
        return GrandLibraryWorldSystem.TrySummonBlankNotebook(player);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<ChewedPage>(12)
        .AddIngredient<OrigamiCardstock>(8)
        .AddIngredient<ForbiddenGraphiteCore>(4)
        .AddIngredient(ItemID.Book, 3)
        .AddTile(TileID.Bookcases)
        .Register();
}
