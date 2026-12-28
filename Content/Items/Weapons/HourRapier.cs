using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class HourRapier : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 18;
        Item.knockBack = 3;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 12;
        Item.autoReuse = Item.noMelee = Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<HourThrust>();
        Item.shootSpeed = 1f;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 60);
        Item.UseSound = SoundID.Item1;
    }

    private int ticks;
    private ulong last;

    public override bool Shoot(Player player, Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source,
        Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        if (Main.GameUpdateCount - last > 45)
            ticks = 0;
        last = Main.GameUpdateCount;
        ticks = (ticks + 1) % 5;
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, ticks);
        if (ticks == 0)
            Projectile.NewProjectile(source, position, velocity, type, damage * 2, knockback * 2, player.whoAmI, 5);
        return false;
    }
}
