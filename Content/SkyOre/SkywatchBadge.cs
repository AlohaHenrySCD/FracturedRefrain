using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.SkyOre;

public sealed class SkywatchBadge : ModItem
{
    public override string LocalizationCategory => "SkyOre.Items";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetDamage(DamageClass.Generic) += SkyMotion.Badge(player.velocity.Y,
            player.mount.Active, player.pulley, player.grappling[0]);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddRecipeGroup(Common.Systems.AetherglintSystem.SkyBars, 6)
        .AddIngredient(ItemID.SoulofFlight, 15)
        .AddIngredient(ItemID.SunplateBlock, 12)
        .AddTile(TileID.MythrilAnvil)
        .Register();
}
