using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class BallLightningOrb : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.timeLeft = 270;
        Projectile.penetrate = -1;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.velocity *= 0.996f;
        Projectile.rotation += 0.08f;
        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(Projectile.Center, 0.65f, 0.92f, 1f);
            if (Main.rand.NextBool(4))
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(10f, 10f);
                Dust.NewDustPerfect(Projectile.Center + offset, DustID.Electric, offset * 0.08f, Scale: 0.55f).noGravity = true;
            }
        }
        if (Projectile.timeLeft % 45 == 0)
            LoongArc.Discharge(Projectile, 220f, Projectile.damage);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            Collision.HitTiles(Projectile.position, oldVelocity, Projectile.width, Projectile.height);
            SoundEngine.PlaySound(SoundID.Item94 with { Volume = 0.55f, Pitch = 0.2f }, Projectile.Center);
        }
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        for (int i = 0; i < 16; i++)
        {
            Vector2 dir = (i * MathHelper.TwoPi / 16f).ToRotationVector2();
            Vector2 vel = dir * Main.rand.NextFloat(2.2f, 5.4f);
            Dust.NewDustPerfect(Projectile.Center + dir * 4f, DustID.Electric, vel, Scale: Main.rand.NextFloat(0.75f, 1.15f)).noGravity = true;
        }
        Lighting.AddLight(Projectile.Center, 0.85f, 0.98f, 1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;
        float pulse = 0.94f + 0.08f * MathF.Sin(Projectile.timeLeft * 0.22f);
        float fade = MathF.Min(1f, Projectile.timeLeft / 20f);

        // Luminous white-core, soft cyan-blue magical orb (no heavy dark rock outline).
        Main.EntitySpriteDraw(tex, pos, null, new Color(110, 225, 255, 0) * (0.55f * fade),
            -Projectile.rotation * 0.7f, origin, pulse * 1.28f, SpriteEffects.None);
        Main.EntitySpriteDraw(tex, pos, null, new Color(220, 248, 255, 0) * (0.85f * fade),
            Projectile.rotation, origin, pulse, SpriteEffects.None);
        Main.EntitySpriteDraw(tex, pos, null, Color.White * fade,
            Projectile.rotation * 1.4f, origin, pulse * 0.78f, SpriteEffects.None);
        return false;
    }
}
