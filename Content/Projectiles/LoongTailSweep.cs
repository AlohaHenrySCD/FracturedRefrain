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

    public override void AI()
    {
        NPC owner = Main.npc[(int)Projectile.ai[0]];
        if (owner.active && owner.ModNPC is AzureLoong dragon && dragon.BodyAttack
            && Projectile.ai[1] == owner.ai[0])
            Projectile.timeLeft = 2;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        NPC owner = Main.npc[(int)Projectile.ai[0]];
        return owner.active && owner.ModNPC is AzureLoong dragon && dragon.HitsBody(targetHitbox);
    }
}
