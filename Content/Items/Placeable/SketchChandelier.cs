using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class SketchChandelier : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SketchChandelierTile>());
        Item.width = 34;
        Item.height = 34;
        Item.value = Item.buyPrice(copper: 60);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<SketchPaperBlock>(6)
        .AddIngredient(ItemID.Torch, 3)
        .AddIngredient(ItemID.Chain)
        .AddTile(TileID.WorkBenches)
        .Register();
}
