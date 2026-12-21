using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.Library;

public sealed class MirrorBeamProj : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.hostile = Projectile.npcProj = true;
        Projectile.timeLeft = 125;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Projectile.Center, 0.1f, 0.6f, 0.8f);
    }
}
