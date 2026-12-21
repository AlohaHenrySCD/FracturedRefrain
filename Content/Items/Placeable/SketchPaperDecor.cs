using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class SketchPaperDecor : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SketchPaperDecorTile>());
        Item.width = 32;
        Item.height = 32;
        Item.value = Item.buyPrice(copper: 30);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<SketchPaperBlock>(3)
        .AddTile(TileID.WorkBenches)
        .Register();
}
