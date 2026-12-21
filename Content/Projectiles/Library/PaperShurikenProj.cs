using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.Library;

public sealed class PaperShurikenProj : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.hostile = Projectile.npcProj = true;
        Projectile.timeLeft = 180;
    }

    public override void AI() => Projectile.rotation += 0.32f;

    public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.Bleeding, 300);
}
