using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Armor;

[AutoloadEquip(EquipType.Legs)]
public sealed class ClockGreaves : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.defense = 5;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 30);
    }

    public override void UpdateEquip(Player player)
    {
        player.GetCritChance(DamageClass.Generic) += 3;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<ClockworkBrass>(5)
        .AddRecipeGroup(RecipeGroupID.IronBar, 2)
        .AddTile(TileID.Anvils)
        .Register();
}
