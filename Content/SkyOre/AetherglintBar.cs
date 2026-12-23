using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.SkyOre;

public sealed class AetherglintBar : ModItem
{
    public override string LocalizationCategory => "SkyOre.Items";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    public override void SetDefaults()
    {
        Item.width = 30;
        Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(silver: 4);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<AetherglintOre>(4)
        .AddTile(TileID.Furnaces)
        .Register();
}
