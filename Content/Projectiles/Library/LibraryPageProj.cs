using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.Library;

public sealed class LibraryPageProj : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.npcProj = Projectile.friendly = true;
        Projectile.timeLeft = 140;
    }

    public override void AI()
    {
        // Town attacks use the default ai[0]. Only the bookworm sets it to 1.
        Projectile.hostile = Projectile.ai[0] == 1;
        Projectile.friendly = !Projectile.hostile;
        Projectile.rotation += 0.16f;
        Projectile.velocity.Y += Projectile.hostile ? 0.18f : 0.03f;
    }
}
