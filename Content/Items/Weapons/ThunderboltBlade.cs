using FracturedRefrain.Common.Players;
using Terraria.DataStructures;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class ThunderboltBlade : ModItem
{
    public override void SetDefaults()
    {
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
        Item.width = Item.height = 48;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 38;
        Item.knockBack = 5f;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useAnimation = Item.useTime = 28;
        Item.autoReuse = true;
        Item.UseSound = SoundID.Item1;
        Item.shoot = ModContent.ProjectileType<PlayerThunderboltStrike>();
        Item.shootSpeed = 1f;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<AzureLoongPlayer>();
        if (player.whoAmI == Main.myPlayer && state.strikeCooldown == 0)
        {
            state.strikeCooldown = 28;
            Projectile.NewProjectile(source, Main.MouseWorld, Vector2.Zero, type, damage, knockback, player.whoAmI);
        }
        return false;
    }
}
