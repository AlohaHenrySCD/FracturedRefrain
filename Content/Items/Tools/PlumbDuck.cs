using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class PlumbDuck : ModItem
{
    public override string LocalizationCategory => "PlumbDuck.Items";

    public override void SetDefaults()
    {
        Item.width = DuckPlummet.Width;
        Item.height = DuckPlummet.Height;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 24;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
    }

    public override bool? CanAutoReuseItem(Player player) => false;

    // Leave tile interactions and ticket inspection to the normal right-click pipeline.
    public override bool AltFunctionUse(Player player)
    {
        if (player.HeldItem.type != Type)
            return false;
        int type = ModContent.ProjectileType<DuckPlummet>();
        foreach (Projectile duck in Main.ActiveProjectiles)
            if (duck.owner == player.whoAmI && duck.type == type)
                return true;
        return false;
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return true;

        bool recall = player.altFunctionUse == 2;
        Vector2 anchor = Main.MouseWorld.Floor();
        if (!recall && !DuckPlummet.CanPlace(player.Center, anchor))
            return true; // Consume this swing so moving the cursor can't retry it.

        int type = ModContent.ProjectileType<DuckPlummet>();
        foreach (Projectile duck in Main.ActiveProjectiles)
            if (duck.owner == player.whoAmI && duck.type == type)
                duck.Kill();

        if (!recall)
            Projectile.NewProjectile(player.GetSource_ItemUse(Item), anchor, Vector2.Zero, type, 0, 0f, player.whoAmI);
        return true;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddRecipeGroup(RecipeGroupID.Wood, 8)
        .AddRecipeGroup(RecipeGroupID.IronBar, 2)
        .AddIngredient(ItemID.Rope, 12)
        .AddIngredient(ItemID.Glowstick, 3)
        .AddTile(TileID.WorkBenches)
        .Register();
}
