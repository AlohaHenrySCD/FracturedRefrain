using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class CinderboneGreatsword : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 80;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 380;
        Item.crit = 14;
        Item.knockBack = 7;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 14;
        Item.autoReuse = Item.noUseGraphic = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item1;
        Item.shoot = ModContent.ProjectileType<CinderboneSwingProj>();
        Item.shootSpeed = 30;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player) =>
        player.altFunctionUse != 2 || player.GetModPlayer<TriadSoulCorePlayer>().LungeCooldown == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        bool lunge = player.altFunctionUse == 2;
        int fangs = state.Fangs;
        int step = lunge ? 3 : state.Combo;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        if (lunge)
        {
            state.Fangs = 0;
            state.LungeCooldown = 90;
            state.ContactGrace = 14;
            player.velocity = dir * 29;
        }
        else
        {
            state.Combo = (step + 1) % 3;
        }

        int frames = System.Math.Max(1, player.itemAnimationMax);
        int waves = lunge ? fangs * 2 : step == 2 ? 3 : 2;
        for (int i = 0; i < waves; i++)
        {
            float side = i - (waves - 1) * .5f;
            Vector2 offset = step < 2 ? dir.RotatedBy(MathHelper.PiOver2) * (side * 56) : Vector2.Zero;
            float angle = lunge ? side * MathHelper.TwoPi / waves : step == 2 ? side * .22f : -side * .24f;
            Projectile.NewProjectile(source, player.MountedCenter + offset, dir.RotatedBy(angle) * (lunge ? 36 : 30),
                ModContent.ProjectileType<CinderFangSlash>(), (int)(damage * (lunge ? 1 : step == 2 ? 1.35f : .9f)),
                knockback * .5f, player.whoAmI, lunge ? CinderFangSlash.Fang : step == 2 ? CinderFangSlash.Heavy : 0);
        }

        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type,
            (int)(damage * (lunge ? 1 + .35f * fangs : step == 2 ? 2.1f : 1f)),
            knockback, player.whoAmI, step, dir.ToRotation(), frames * 4);
        return false;
    }
}
