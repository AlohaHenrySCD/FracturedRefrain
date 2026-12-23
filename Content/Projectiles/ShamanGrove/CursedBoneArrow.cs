using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class CursedBoneArrow : ArmAttack
{
    internal override float DrawRotation => Projectile.velocity.ToRotation();
    protected override int WardRadius => 21;
    internal const int RawDamage = 25;
    internal const float Gravity = .14f, Speed = 14f;

    // Gravity is applied before movement. Solve for flight time on the low arc,
    // including the full-draw offset of the arrow center behind the grip.
    internal static Vector2 Aim(Vector2 delta, float setback, int facing)
    {
        float time = (delta.Length() + setback) / Speed;
        Vector2 travel = delta;
        for (int i = 0; i < 12; i++)
        {
            travel.Y = delta.Y - Gravity * time * (time + 1) * .5f;
            time = (travel.Length() + setback) / Speed;
        }
        return travel.SafeNormalize(Vector2.UnitX * facing);
    }

    public override void SetDefaults() => Configure(12, 100);

    protected override bool Advance()
    {
        Projectile.velocity.Y += Gravity;
        return true;
    }

    protected override void Trail() =>
        Dust.NewDustPerfect(Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 17,
            DustID.PurpleTorch, -Projectile.velocity * .1f).noGravity = true;
}
