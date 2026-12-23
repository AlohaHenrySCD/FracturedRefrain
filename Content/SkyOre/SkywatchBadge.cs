using System;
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
        bool risingOrFalling = MathF.Abs(player.velocity.Y) > 0.5f
            && !player.mount.Active && !player.pulley && player.grappling[0] < 0;
        player.GetDamage(DamageClass.Generic) += risingOrFalling ? 0.20f : 0.12f;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<AetherglintBar>(6)
        .AddIngredient(ItemID.SoulofFlight, 5)
        .AddTile(TileID.MythrilAnvil)
        .Register();
}
