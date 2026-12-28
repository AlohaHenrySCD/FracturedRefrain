using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Armor;

[AutoloadEquip(EquipType.Head)]
public sealed class StarMask : ClockMask
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.defense = 3;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 30);
    }

    public override void UpdateEquip(Player player)
    {
        player.statManaMax2 += 40;
        player.manaCost -= .08f;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<ClockworkBrass>(5)
        .AddRecipeGroup(RecipeGroupID.IronBar, 2)
        .AddTile(TileID.Anvils)
        .Register();
}
