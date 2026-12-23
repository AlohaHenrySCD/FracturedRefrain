using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class TruantChalk : ModItem
{
    internal const int ShotInterval = 27;

    public override void SetStaticDefaults()
    {
        Item.staff[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 13;
        Item.knockBack = 2f;
        Item.mana = 5;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = ShotInterval;
        Item.useLimitPerAnimation = 1;
        Item.channel = true;
        Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<ChalkStroke>();
        Item.shootSpeed = ChalkStroke.Speed;
        Item.rare = ItemRarityID.White;
        Item.value = Item.sellPrice(copper: 40);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        // Item use has already paid for the entire stroke, even with exactly 5 mana left.
        if (Main.myPlayer == player.whoAmI)
            Projectile.NewProjectile(source, player.Center, Vector2.Zero, type, damage, knockback, player.whoAmI);

        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.StoneBlock, 20)
            .AddRecipeGroup(RecipeGroupID.Wood, 8)
            .AddIngredient(ItemID.FallenStar)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}
