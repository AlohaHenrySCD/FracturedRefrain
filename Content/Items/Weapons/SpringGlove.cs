using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class SpringGlove : ModItem
{
    public override string LocalizationCategory => "SpringGlove.Items";

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 24;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 26;
        Item.knockBack = 4f;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 24;
        Item.useLimitPerAnimation = 1;
        Item.autoReuse = Item.noUseGraphic = Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<SpringFist>();
        Item.shootSpeed = 1f;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 40);
        Item.UseSound = SoundID.Item1;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
            Projectile.NewProjectile(source, player.MountedCenter, velocity.SafeNormalize(Vector2.UnitX * player.direction),
                Item.shoot, damage, knockback, player.whoAmI, player.itemAnimationMax);
        return false;
    }

    public override void AddRecipes()
    {
        foreach (int bar in new[] { ItemID.DemoniteBar, ItemID.CrimtaneBar })
            CreateRecipe()
                .AddIngredient(bar, 4)
                .AddRecipeGroup(RecipeGroupID.IronBar, 4)
                .AddIngredient(ItemID.Silk, 3)
                .AddTile(TileID.Anvils)
                .AddCondition(Condition.DownedEowOrBoc)
                .Register();
    }
}
