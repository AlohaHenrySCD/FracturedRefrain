using FracturedRefrain.Common.Projectiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class CinderFangSlash : WyrmPlayerShot
{
    internal override bool Derived => true;
    public override void SetDefaults() => Defaults(44, 48, DamageClass.Melee, -1);

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Glow(0);
    }
}
