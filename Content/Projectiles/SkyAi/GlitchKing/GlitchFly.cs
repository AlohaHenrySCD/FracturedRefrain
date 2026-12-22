using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchFly : GlitchKingProjectile
{
    protected override int Frames => 2;
    protected override int RawDamage => 18;
    protected override int Lifetime => 205;
    protected override Point Hitbox => new(32, 29);
    protected override float Scale => 1.25f;

    protected override void Step()
    {
        Projectile.frame = Age % 2;
        Projectile.rotation = (Age % 3 - 1) * 0.14f;
        int beat = Fast ? 14 : 18;
        if (Authority && (Age == 1 || (Age + Variant * 3) % beat == 0))
        {
            int turn = (Age / beat + Variant) % 5;
            Vector2 aim = (TargetCenter - Projectile.Center).SafeNormalize(Vector2.UnitY);
            Projectile.velocity = aim.RotatedBy((turn % 2 == 0 ? -1 : 1) * (0.28f + turn * 0.13f)) *
                ((Fast ? 12 : 9) + turn);
            Projectile.netUpdate = true;
        }
        Projectile.velocity.Y += (Age % 4) switch { 0 => -2f, 2 => 2f, _ => 0f };
        Projectile.spriteDirection = Projectile.velocity.X < 0 ? -1 : 1;
    }
}
