using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class SatelliteBladeWave : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 160;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(Projectile.Center, 0.05f, 0.65f, 0.85f);
        for (int i = 0; i < 2; i++)
            Dust.NewDustPerfect(Arc(Main.rand.NextFloat(-52, 52)), DustID.IceTorch,
                -Projectile.velocity * 0.12f, Alpha: 64, Scale: 1.1f).noGravity = true;
    }

    // Follow the crescent's spine from tip to tip, leaving the hollow side open.
    private Vector2 Arc(float y)
    {
        float t = 1 - y * y / (56 * 56);
        return Projectile.Center + new Vector2(42 * t - 10 * t * t - 32, y).RotatedBy(Projectile.rotation);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        Vector2 start = Arc(-56);
        for (int y = -42; y <= 56; y += 14)
        {
            Vector2 end = Arc(y);
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                start, end, 16 - System.Math.Abs(y - 7) / 4f, ref distance))
                return true;
            start = end;
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D wave = TextureAssets.Projectile[Type].Value;
        for (int i = 3; i >= 0; i--)
            Main.spriteBatch.Draw(wave, Projectile.Center - Main.screenPosition - Projectile.velocity * (i * 0.62f),
                null, i == 0 ? Color.White : new Color(30, 215, 255, 0) * (0.55f - i * 0.13f),
                Projectile.rotation, new Vector2(34, 56), 1f, SpriteEffects.None, 0);
        return false;
    }
}
