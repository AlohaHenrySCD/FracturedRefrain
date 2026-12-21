using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class SketchChest : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SketchChestTile>());
        Item.width = 32;
        Item.height = 28;
        Item.value = Item.buyPrice(copper: 80);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<SketchPaperBlock>(8)
        .AddRecipeGroup(RecipeGroupID.IronBar, 2)
        .AddTile(TileID.WorkBenches)
        .Register();
}
