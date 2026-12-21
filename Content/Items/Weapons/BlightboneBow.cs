using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class BlightboneBow : ModItem
{
    internal bool Releasing;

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
        Item.channel = Item.noUseGraphic = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.shoot = ModContent.ProjectileType<BlightboneBowHoldout>();
        Item.shootSpeed = 18;
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool NeedsAmmo(Player player) => player.altFunctionUse != 2;
    public override bool CanConsumeAmmo(Item ammo, Player player) => Releasing;

    public override bool CanUseItem(Player player) => player.ownedProjectileCounts[Item.shoot] == 0 &&
        (player.altFunctionUse != 2 || player.GetModPlayer<TriadSoulCorePlayer>().AnchorCooldown == 0 &&
        player.ownedProjectileCounts[ModContent.ProjectileType<BlightAnchorScythe>()] == 0);

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        if (player.altFunctionUse == 2)
        {
            player.GetModPlayer<TriadSoulCorePlayer>().AnchorCooldown = 240;
            player.velocity -= dir * 7;
            Projectile.NewProjectile(source, player.Center, dir * 25,
                ModContent.ProjectileType<BlightAnchorScythe>(), player.GetWeaponDamage(Item), 3, player.whoAmI);
        }
        else
            Projectile.NewProjectile(source, player.Center, dir, Item.shoot, 0, 0, player.whoAmI);
        return false;
    }
}
