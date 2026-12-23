using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class HellBell : ForgeWeapon
{
    public override int Index => 1;
    private bool lowerBarrel;

    public override void SetDefaults()
    {
        Configure(DamageClass.Ranged, 24, 28, ProjectileID.Bullet, 9f);
        Item.useAmmo = AmmoID.Bullet;
        Item.UseSound = SoundID.Item36;
    }

    public override float UseSpeedMultiplier(Player player) =>
        (player.altFunctionUse == 2 ? .57f : 1f) * (Refit == 2 ? 1.18f : 1f);

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 direction = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 normal = new(-direction.Y, direction.X);
        float spread = Refit switch { 1 => .048f, 2 => .138f, _ => .087f };
        if (Refit == 1)
            velocity *= 1.25f;

        void Barrel(int side)
        {
            Vector2 muzzle = position + normal * (side * 4);
            for (int i = 0; i < 4; i++)
            {
                float angle = spread * (i - 1.5f + side * .25f);
                Projectile.NewProjectile(source, muzzle, velocity.RotatedBy(angle),
                    type, damage, knockback, player.whoAmI);
            }
            if (Refit == 3)
                Projectile.NewProjectile(source, muzzle, direction.RotatedBy(side * .06f) * 11f,
                    ModContent.ProjectileType<SlagRound>(), damage, knockback, player.whoAmI);
        }

        if (player.altFunctionUse == 2)
        {
            Barrel(-1);
            Barrel(1);
            player.velocity -= direction * (Refit == 2 ? 16f : 12f);
            player.velocity = Vector2.Clamp(player.velocity, new Vector2(-22), new Vector2(22));
        }
        else
        {
            Barrel(lowerBarrel ? 1 : -1);
            lowerBarrel = !lowerBarrel;
        }
    }
}

public sealed class SlagRound : ForgeShot
{
    public override void SetDefaults() => SetShot(DamageClass.Ranged, 12, 60, 3);

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity.Y += .18f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        target.AddBuff(BuffID.OnFire, 180);

    public override void PostDraw(Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector2 nose = Projectile.Center + Projectile.rotation.ToRotationVector2() * 5;
        float flash = MathHelper.Clamp((Projectile.timeLeft - 50) / 10f, 0f, 1f);
        WeaponLight.Glow(nose, 24 + 10 * flash, ForgeColors.Iron, .35f);
        WeaponLight.Star(nose, 11 + 16 * flash, ForgeColors.Gold, .35f + flash * .42f, Projectile.rotation);
    }
}
