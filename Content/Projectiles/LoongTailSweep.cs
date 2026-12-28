using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongTailSweep : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.hostile = true;
        Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 2;
    }

    private AzureLoong Owner =>
        LoongOwner.Head(Projectile.ai[0], Projectile.ai[2]) is { BodyAttack: true } head &&
        head.NPC.ai[0] == Projectile.ai[1] ? head : null;

    public override void AI()
    {
        if (Owner != null)
            Projectile.timeLeft = 2;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Owner?.HitsBody(targetHitbox) == true;
}
