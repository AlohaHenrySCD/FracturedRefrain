using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class MarbleSoda : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 40;
        Item.height = 18;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 60);
        Item.DamageType = DamageClass.Ranged;
        Item.damage = 19;
        Item.knockBack = 2f;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 21;
        Item.useLimitPerAnimation = 1;
        Item.autoReuse = Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<SodaMarble>();
        Item.shootSpeed = 13f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player) => player.GetModPlayer<MarbleSodaPlayer>().CanUse;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return false;

        if (player.altFunctionUse == 2)
            player.GetModPlayer<MarbleSodaPlayer>().Begin(Item, damage, knockback, velocity.Length());
        else
        {
            SoundEngine.PlaySound(SoundID.Item96, player.Center);
            Projectile.NewProjectile(source, player.MountedCenter, velocity, type, damage, knockback, player.whoAmI);
        }
        return false;
    }
}
