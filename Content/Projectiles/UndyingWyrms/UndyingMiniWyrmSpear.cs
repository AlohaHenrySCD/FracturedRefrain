using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingMiniWyrmSpear : WyrmPlayerShot
{
    internal override int MarkSoul => 1;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionShot[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
    }

    public override void SetDefaults()
    {
        Defaults(26, 76, DamageClass.Summon, -1);
        Projectile.penetrate = 2;
    }

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Glow(1);
    }
}
