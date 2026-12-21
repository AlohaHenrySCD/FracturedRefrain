using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class SketchBookcase : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SketchBookcaseTile>());
        Item.width = 28;
        Item.height = 38;
        Item.value = Item.buyPrice(copper: 200);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<SketchPaperBlock>(20)
        .AddIngredient(ItemID.Book, 10)
        .AddTile(TileID.WorkBenches)
        .Register();
}
