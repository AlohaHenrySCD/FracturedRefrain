using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchCoin : GlitchKingProjectile
{
    protected override int Frames => 4;
    protected override int RawDamage => 18;
    protected override int Lifetime => 360;
    protected override Point Hitbox => new(28, 30);
    protected override float Scale => 1.25f;

    protected override void Step()
    {
        if (Variant == 0)
            return;
        // Every segment follows the same path by arc length, including around corners.
        int distance = Age * (Fast ? 18 : 14) - (Variant - 1) * 44;
        int section = distance / 1040;
        int along = distance % 1040;
        int x = section * 720 + System.Math.Min(720, along);
        int y = section % 2 == 0 ? System.Math.Max(0, along - 720) : 320 - System.Math.Max(0, along - 720);
        Projectile.Center = Origin + new Vector2(x, Origin.Y > Center.Y ? -y : y);
    }
}
