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
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 72;
        Item.DamageType = DamageClass.Ranged;
        Item.damage = 310;
        Item.crit = 12;
        Item.knockBack = 4.5f;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 16;
        Item.useAmmo = AmmoID.Arrow;
        Item.autoReuse = Item.noUseGraphic = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item5;
        Item.shoot = ModContent.ProjectileType<BlightScytheArrow>();
        Item.shootSpeed = 26;
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool NeedsAmmo(Player player) => player.altFunctionUse != 2;
    public override bool CanConsumeAmmo(Item ammo, Player player) => player.altFunctionUse != 2;

    public override bool CanUseItem(Player player) =>
        player.altFunctionUse != 2 || player.GetModPlayer<TriadSoulCorePlayer>().AnchorCooldown == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<BlightboneBowHoldout>(),
            0, 0, player.whoAmI, player.itemAnimationMax);
        if (player.altFunctionUse == 2)
        {
            state.AnchorCooldown = 150;
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.owner == player.whoAmI && p.ModProjectile is BlightAnchorScythe)
                    p.Kill();
            Projectile.NewProjectile(source, player.Center, dir * 36,
                ModContent.ProjectileType<BlightAnchorScythe>(), player.GetWeaponDamage(Item), 3, player.whoAmI);
            return false;
        }

        int bone = ModContent.ProjectileType<BlightScytheArrow>();
        // PickAmmo already applied the ammo stats and conservation roll for this volley.
        Projectile.NewProjectile(source, position, velocity, bone, (int)(damage * 1.75f), knockback, player.whoAmI);
        int side = state.BowVolley % 2 == 0 ? 1 : -1;
        Projectile.NewProjectile(source, position, dir.RotatedBy(side * .14f) * 26, bone,
            (int)(damage * .85f), knockback, player.whoAmI, BlightScytheArrow.Seeker);
        if (++state.BowVolley == 3)
        {
            state.BowVolley = 0;
            BlightScytheArrow.Cross(source, player, damage);
        }
        return false;
    }
}
