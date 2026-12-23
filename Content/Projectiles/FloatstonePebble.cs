using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FloatstonePebble : ModProjectile
{
    public override string LocalizationCategory => "Floatstone.Projectiles";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        // Center the hitbox on the stone at (7, 6), leaving the string below it.
        DrawOffsetX = -2;
        DrawOriginOffsetY = -1;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.aiStyle = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 32;
    }

    public override void AI()
    {
        if (++Projectile.ai[0] > 12f)
            Projectile.velocity.Y -= 0.18f;
    }
}
