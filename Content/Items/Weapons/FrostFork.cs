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
        Item.damage = 50;
        Item.knockBack = 4f;
        Item.mana = 8;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 14;
        Item.channel = true;
        Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<FrostForkProj>();
        Item.shootSpeed = 18f;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 3);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        // The initial item use already paid for the first fork.
        Projectile.NewProjectile(source, player.Center, Vector2.Zero, type, damage, knockback,
            player.whoAmI, ai0: 1f, ai1: velocity.ToRotation());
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
