using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.SkyOre;

public sealed class CloudcityProbe : ModItem
{
    public override string LocalizationCategory => "SkyOre.Items";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 30;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void UpdateInfoAccessory(Player player) => player.accOreFinder = true;

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.findTreasure = true;
        player.pickSpeed -= 0.25f;
        player.equippedAnyTileRangeAcc = true;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddRecipeGroup(Common.Systems.AetherglintSystem.SkyBars, 4)
        .AddIngredient(ItemID.SoulofFlight, 10)
        .AddIngredient(ItemID.Cloud, 20)
        .AddIngredient(ItemID.MetalDetector)
        .AddTile(TileID.MythrilAnvil)
        .Register();
}
