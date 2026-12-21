using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class WeaveboneStaff : ModItem
{
    public override void SetStaticDefaults() => Item.staff[Type] = true;

    public override void SetDefaults()
    {
        Item.width = Item.height = 64;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 155;
        Item.mana = 18;
        Item.knockBack = 2;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 26;
        Item.autoReuse = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item73;
        Item.shoot = ModContent.ProjectileType<WeaveChainSigil>();
        Item.shootSpeed = 1;
    }

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        position = Main.MouseWorld;
        velocity = Vector2.Zero;
    }
}
