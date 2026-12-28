using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class FloatstoneSlingshot : ModItem
{
    public override string LocalizationCategory => "Floatstone.Items";

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 30;
        Item.DamageType = DamageClass.Ranged;
        Item.damage = 10;
        Item.knockBack = 2f;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 19;
        Item.autoReuse = true;
        Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<FloatstonePebble>();
        Item.shootSpeed = 16f;
        Item.rare = ItemRarityID.White;
        Item.value = Item.sellPrice(copper: 20);
        Item.UseSound = SoundID.Item5;
    }

    private int shots;

    public override bool Shoot(Player player, Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source,
        Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        shots = (shots + 1) % 4;
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, shots == 0 ? 1 : 0);
        return false;
    }

    public override Vector2? HoldoutOffset() => new(-11, -6);

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.Wood, 10)
            .AddIngredient(ItemID.StoneBlock, 5)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}
