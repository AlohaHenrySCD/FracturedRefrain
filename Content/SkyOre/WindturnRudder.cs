using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.SkyOre;

public sealed class WindturnRudder : ModItem
{
    public override string LocalizationCategory => "SkyOre.Items";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 28;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<WindturnRudderPlayer>().Equipped = true;

    public override void AddRecipes() => CreateRecipe()
        .AddRecipeGroup(Common.Systems.AetherglintSystem.SkyBars, 5)
        .AddIngredient(ItemID.SoulofFlight, 12)
        .AddIngredient(ItemID.Feather, 10)
        .AddTile(TileID.MythrilAnvil)
        .Register();
}
