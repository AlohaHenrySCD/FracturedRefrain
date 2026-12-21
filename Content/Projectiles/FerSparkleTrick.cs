using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FerSparkleTrick : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.npcProj = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
    }

    public override void AI()
    {
        Projectile.velocity.Y += 0.08f;
        if (Projectile.velocity.Y > 12f)
        {
            Projectile.velocity.Y = 12f;
        }

        Projectile.rotation += 0.22f * Projectile.direction;

        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(Projectile.Center, 0.16f, 0.52f, 0.50f);

            if (Main.rand.NextBool(2))
            {
                int dustType = Main.rand.NextBool(3) ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    dustType,
                    -Projectile.velocity.X * 0.2f,
                    -Projectile.velocity.Y * 0.2f,
                    100,
                    default,
                    Main.rand.NextFloat(0.75f, 1.05f));
                dust.noGravity = true;
            }
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.penetrate--;
        if (Projectile.penetrate <= 0)
        {
            Projectile.Kill();
            return false;
        }

        if (Projectile.velocity.X != oldVelocity.X)
        {
            Projectile.velocity.X = -oldVelocity.X * 0.65f;
        }

        if (Projectile.velocity.Y != oldVelocity.Y)
        {
            Projectile.velocity.Y = -oldVelocity.Y * 0.65f;
        }

        if (Main.myPlayer == Projectile.owner)
        {
            Projectile.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.45f }, Projectile.Center);
        }

        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        for (int i = 0; i < 8; i++)
        {
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Vector2 speed = Main.rand.NextVector2Circular(2.8f, 2.8f);
            Dust dust = Dust.NewDustPerfect(Projectile.Center, dustType, speed, 80, default, Main.rand.NextFloat(0.85f, 1.2f));
            dust.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.Item25 with { Volume = 0.45f, Pitch = 0.2f }, Projectile.Center);
    }
}
