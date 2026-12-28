using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class FrostFork : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.staff[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 56;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 160;
        Item.knockBack = 4f;
        Item.mana = 8;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 14;
        Item.channel = true;
        Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<FrostForkProj>();
        Item.shootSpeed = 22f;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 3);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI != Main.myPlayer) return false;
        // The cast pays for the lead shot. The empty formation buys its first lance later.
        Projectile.NewProjectile(source, player.Center, velocity, type, damage, knockback, player.whoAmI);
        Projectile.NewProjectile(source, player.Center, Vector2.Zero, type, damage, knockback,
            player.whoAmI, ai0: FrostForkProj.Empty, ai1: velocity.ToRotation());
        return false;
    }

    public override void AddRecipes()
    {
        foreach (int bar in new[] { ItemID.AdamantiteBar, ItemID.TitaniumBar })
        {
            CreateRecipe()
                .AddIngredient(ItemID.FrostCore)
                .AddIngredient(bar, 12)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
}
