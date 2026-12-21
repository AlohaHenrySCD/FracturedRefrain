using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class BallLightningRifle : ModItem
{
    public override void SetDefaults()
    {
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
        Item.DefaultToRangedWeapon(ModContent.ProjectileType<BallLightningShot>(), AmmoID.Bullet, 20, 11f, true);
        Item.width = 84;
        Item.height = 36;
        Item.damage = 26;
        Item.knockBack = 3f;
        Item.UseSound = SoundID.Item11;
    }

    public override Vector2? HoldoutOffset() => new(-6, 0);

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback) => type = Item.shoot;
}
