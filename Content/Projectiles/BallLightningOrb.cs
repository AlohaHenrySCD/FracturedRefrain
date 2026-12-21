using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class BallLightningOrb : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.timeLeft = 270;
        Projectile.penetrate = -1;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.velocity *= 0.996f;
        Projectile.rotation += 0.09f;
        if (Projectile.timeLeft % 45 == 0)
            LoongArc.Discharge(Projectile, 220f, Projectile.damage);
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;
}
