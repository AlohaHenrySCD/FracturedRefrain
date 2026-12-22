using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchBarrel : GlitchKingProjectile
{
    protected override int Frames => 4;
    protected override int RawDamage => 24;
    protected override int Lifetime => 285;
    protected override Point Hitbox => new(38, 38);

    protected override void Step()
    {
        Projectile.frame = Age / 4 % 4;
        Projectile.rotation += Projectile.velocity.X / 40;
        Projectile.velocity.Y += 0.48f;
        // Top surface of the two y=35 rails is eight pixels above the tile center.
        float floor = Center.Y + 35 * 16 - 8 - Projectile.height / 2;
        if (Projectile.Center.Y + Projectile.velocity.Y > floor)
        {
            Projectile.Center = new(Projectile.Center.X, floor);
            Projectile.velocity.Y = Fast ? -10 : -8;
        }
    }
}
