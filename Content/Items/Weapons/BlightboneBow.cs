using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class BlightboneBow : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 72;
        Item.DamageType = DamageClass.Ranged;
        Item.damage = 145;
        Item.knockBack = 4;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 19;
        Item.useAmmo = AmmoID.Arrow;
        Item.autoReuse = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item5;
        Item.shoot = ModContent.ProjectileType<BlightScytheArrow>();
        Item.shootSpeed = 18;
    }

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback) => type = Item.shoot;
}
