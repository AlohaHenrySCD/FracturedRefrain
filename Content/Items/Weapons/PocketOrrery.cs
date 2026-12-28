using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class PocketOrrery : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 28;
        Item.knockBack = 3;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 36;
        Item.autoReuse = Item.noMelee = Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<OrreryDial>();
        Item.shootSpeed = 1f;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 60);
        Item.UseSound = SoundID.Item8;
        Item.mana = 9;
    }

    public override bool Shoot(Player player, Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source,
        Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 travel = (Main.MouseWorld - position).Length() > 400
            ? velocity.SafeNormalize(Vector2.UnitX) * 400 : Main.MouseWorld - position;
        Projectile.NewProjectile(source, position, travel / 16, type, damage, knockback, player.whoAmI);
        return false;
    }
}
