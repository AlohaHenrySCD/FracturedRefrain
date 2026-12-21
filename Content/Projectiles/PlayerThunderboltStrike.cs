using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class PlayerThunderboltStrike : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.friendly = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.timeLeft = 10;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server && Projectile.timeLeft == 10)
            SoundEngine.PlaySound(SoundID.Item93, Projectile.Center);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        new Rectangle(projHitbox.X, projHitbox.Y - 360, projHitbox.Width, projHitbox.Height + 360).Intersects(targetHitbox);

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 end = Projectile.Center;
        float fade = Projectile.timeLeft / 10f;
        LoongArc.DrawArc(end - new Vector2(0, 360), end, fade, 4f);
        LoongArc.DrawArc(end - new Vector2(0, 225), end + new Vector2(54, -140), fade);
        LoongArc.DrawArc(end - new Vector2(0, 120), end + new Vector2(-44, -52), fade);
        lightColor = Color.White * fade;
        return true;
    }
}
