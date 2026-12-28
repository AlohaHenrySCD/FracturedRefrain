using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed class CrimsonShuttle : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 36;
        Item.rare = ItemRarityID.Red;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useAnimation = Item.useTime = 30;
        Item.consumable = false;
    }

    public override bool CanUseItem(Player player) => TailorWorld.CanRematch(player);

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer)
            TailorWorld.Request(player);
        return true;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient(ItemID.FragmentSolar)
        .AddIngredient(ItemID.FragmentVortex)
        .AddIngredient(ItemID.FragmentNebula)
        .AddIngredient(ItemID.FragmentStardust)
        .AddTile(TileID.LunarCraftingStation)
        .Register();
}
