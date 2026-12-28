using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public class SeventhPress : ModItem
{
    public override string LocalizationCategory => "SeventhPress.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 54;
        Item.damage = 340;
        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.knockBack = 7f;
        Item.useTime = Item.useAnimation = 14;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.channel = true;
        Item.noUseGraphic = Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<SeventhPressSwing>();
        Item.shootSpeed = 1f;
        Item.rare = ItemRarityID.Lime;
        Item.value = Item.sellPrice(gold: 5);
    }

    public override bool CanUseItem(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<SeventhPressSwing>()] == 0 &&
        player.ownedProjectileCounts[ModContent.ProjectileType<TrialHalberdSwing>()] == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (Main.myPlayer == player.whoAmI)
            Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback,
                player.whoAmI, velocity.X == 0 ? player.direction : velocity.X < 0 ? -1 : 1);
        return false;
    }

    public override void AddRecipes()
    {
        Recipe Press() => CreateRecipe()
            .AddIngredient<ServicePart>(4)
            .AddIngredient<OverloadCore>()
            .AddTile(TileID.MythrilAnvil);

        Press().AddIngredient<InfernalSteel>(6).Register();
        Press().AddIngredient<TrialHalberd>().Register();
    }
}
