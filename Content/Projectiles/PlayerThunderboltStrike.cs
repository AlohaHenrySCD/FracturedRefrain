using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class PlayerThunderboltStrike : ModProjectile
{
    private const int BurstRadius = 64;
    private bool AirBurst => Projectile.ai[0] == 1;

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
        {
            SoundEngine.PlaySound(SoundID.Item93, Projectile.Center);
            for (int i = 0; i < 10; i++)
            {
                Vector2 vel = new Vector2(Main.rand.NextFloat(-4f, 4f), Main.rand.NextFloat(-5f, -1f));
                Dust.NewDustPerfect(Projectile.Center, DustID.Electric, vel, Scale: 0.9f).noGravity = true;
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        AirBurst ? Vector2.DistanceSquared(Projectile.Center, targetHitbox.ClosestPointInRect(Projectile.Center)) <= BurstRadius * BurstRadius :
        new Rectangle(projHitbox.X, projHitbox.Y - 420, projHitbox.Width, projHitbox.Height + 420).Intersects(targetHitbox);

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 end = Projectile.Center;
        float fade = Projectile.timeLeft / 10f;
        if (AirBurst)
        {
            for (int i = 0; i < 6; i++)
                LoongArc.DrawArc(end, end + (i * MathHelper.Pi / 3).ToRotationVector2() * BurstRadius, fade);
            return false;
        }
        LoongArc.DrawArc(end - new Vector2(0, 420), end, fade, 4f);
        LoongArc.DrawArc(end - new Vector2(0, 260), end + new Vector2(54, -145), fade);
        LoongArc.DrawArc(end - new Vector2(0, 140), end + new Vector2(-44, -55), fade);
        return false;
    }
}
