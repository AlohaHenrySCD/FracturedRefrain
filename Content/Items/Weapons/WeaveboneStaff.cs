using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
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
        Item.damage = 245;
        Item.crit = 10;
        Item.mana = 12;
        Item.knockBack = 2;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 14;
        Item.autoReuse = Item.channel = Item.noUseGraphic = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item73;
        Item.shoot = ModContent.ProjectileType<WeaveboneStaffHoldout>();
        Item.shootSpeed = 1;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult = 0f;
    }

    public override bool CanUseItem(Player player) => player.altFunctionUse == 2
        ? player.GetModPlayer<TriadSoulCorePlayer>().CollapseCooldown == 0 && WeaveChainSigil.Any(player)
        : player.ownedProjectileCounts[Item.shoot] == 0;

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 1f / Item.useTime : 1;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 1f / Item.useAnimation : 1;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 focus = WeaveboneStaffHoldout.Focus(player);
        if (player.altFunctionUse == 2)
        {
            WeaveChainSigil.Collapse(player, focus);
            return false;
        }
        int index = Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type,
            damage, knockback, player.whoAmI, 0, focus.X, focus.Y);
        if ((uint)index < Main.maxProjectiles)
            WeaveChainSigil.Open(Main.projectile[index], focus);
        return false;
    }
}
