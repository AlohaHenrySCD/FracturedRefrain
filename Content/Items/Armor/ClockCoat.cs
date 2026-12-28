using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Armor;

[AutoloadEquip(EquipType.Body)]
public sealed class ClockCoat : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.defense = 7;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 30);
    }

    public override void UpdateEquip(Player player)
    {
        player.GetDamage(DamageClass.Generic) += .04f;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<ClockworkBrass>(8)
        .AddRecipeGroup(RecipeGroupID.IronBar, 4)
        .AddTile(TileID.Anvils)
        .Register();
}
