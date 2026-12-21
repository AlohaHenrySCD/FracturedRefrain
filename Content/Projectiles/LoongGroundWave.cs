using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongGroundWave : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 36;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 82;
    }

    public override void AI()
    {
        if (Projectile.ai[0] != 0 && Projectile.width == 56)
        {
            Projectile.Resize(66, 42);
            Projectile.scale = 1.18f;
        }
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.spriteDirection = Projectile.direction;
        Lighting.AddLight(Projectile.Center, 0.1f, 0.6f, 0.8f);
        Dust.NewDustPerfect(Projectile.Bottom, DustID.Electric, -Projectile.velocity * 0.25f).noGravity = true;
    }
}
