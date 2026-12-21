using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightBoneSpear : WyrmHazard
{
    protected override int Duration => 130;
    protected override int Size => 16;

    public override void AI()
    {
        if (Projectile.ai[0] != 0)
            Projectile.velocity = Projectile.velocity.RotatedBy(Projectile.ai[0]);
        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Trail(1);
        }
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;
}
