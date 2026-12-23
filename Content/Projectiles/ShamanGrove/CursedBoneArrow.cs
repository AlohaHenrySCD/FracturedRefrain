using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class CursedBoneArrow : ArmAttack
{
    protected override int WardRadius => 20;
    internal const int RawDamage = 20;
    internal const float Gravity = .14f, Speed = 10f;
    public override void SetDefaults() => Configure(12, 100);

    protected override bool Advance()
    {
        Projectile.velocity.Y += Gravity;
        Projectile.rotation = Projectile.velocity.ToRotation();
        return true;
    }

    protected override void Trail() =>
        Dust.NewDustPerfect(Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 17,
            DustID.PurpleTorch, -Projectile.velocity * .1f).noGravity = true;
}
