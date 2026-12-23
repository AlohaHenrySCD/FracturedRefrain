using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class CursedSlash : ArmAttack
{
    internal override float DrawRotation => Projectile.velocity.ToRotation();
    protected override int WardRadius => 16;
    internal const int RawDamage = 27;
    public override void SetDefaults()
    {
        Configure(28, 22, false);
        Projectile.height = 46;
    }

    protected override void Trail()
    {
        for (int i = -1; i <= 1; i++)
            Dust.NewDustPerfect(Projectile.Center + new Vector2(-6 * i * i, 17 * i).RotatedBy(DrawRotation), DustID.Shadowflame,
                -Projectile.velocity * .25f).noGravity = true;
    }
}
