using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class SketchWorkbench : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SketchWorkbenchTile>());
        Item.width = 32;
        Item.height = 18;
        Item.value = Item.buyPrice(copper: 100);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<SketchPaperBlock>(10)
        .Register();
}
