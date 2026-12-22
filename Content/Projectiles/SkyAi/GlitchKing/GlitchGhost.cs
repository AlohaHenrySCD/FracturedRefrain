using System;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchGhost : GlitchKingProjectile
{
    protected override int Frames => 4;
    protected override int RawDamage => 22;
    protected override int Lifetime => 268;
    protected override Point Hitbox => new(36, 38);

    protected override void Step()
    {
        Projectile.frame = Variant;
        int period = Fast ? 6 : 8;
        if (!Authority || (Age - 1) % period != 0)
            return;
        // Move exactly 72 px per grid edge. Different colors break ties on different axes.
        Vector2 delta = TargetCenter - Projectile.Center;
        bool horizontal = Math.Abs(delta.X) + (Variant % 2 == 0 ? 36 : -36) > Math.Abs(delta.Y);
        if (Math.Abs(delta.X) < 1)
            horizontal = false;
        else if (Math.Abs(delta.Y) < 1)
            horizontal = true;
        Vector2 next = (horizontal ? Vector2.UnitX * Math.Sign(delta.X) : Vector2.UnitY * Math.Sign(delta.Y)) *
            (72 / period);
        if (next != Projectile.velocity)
        {
            Projectile.velocity = next;
            Projectile.netUpdate = true;
        }
    }
}
