using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongTownBolt : ModProjectile
{
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.friendly = Projectile.npcProj = Projectile.ignoreWater = true;
        Projectile.timeLeft = 90;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            Collision.HitTiles(Projectile.position, oldVelocity, Projectile.width, Projectile.height);
            SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.55f, Pitch = 0.2f }, Projectile.Center);
            for (int i = 0; i < 6; i++)
            {
                Vector2 vel = (-oldVelocity.SafeNormalize(Vector2.UnitY)).RotatedByRandom(1.1f) * Main.rand.NextFloat(1.5f, 4f);
                Dust.NewDustPerfect(Projectile.Center, DustID.Electric, vel, Scale: 0.7f).noGravity = true;
            }
        }
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        Texture2D orb = TextureAssets.Projectile[Type].Value;
        Vector2 origin = orb.Size() / 2;
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            Vector2 end = i == 0 ? Projectile.position : Projectile.oldPos[i - 1];
            for (int j = 0; j < 4; j++)
            {
                float t = j / 4f;
                float power = 1 - (i + 1 - t) / Projectile.oldPos.Length;
                Vector2 p = Vector2.Lerp(Projectile.oldPos[i], end, t) + Projectile.Size / 2;
                Main.EntitySpriteDraw(orb, p - Main.screenPosition, null, new Color(105, 230, 255, 0) * (power * 0.55f),
                    0, origin, power, SpriteEffects.None);
            }
        }
        Main.EntitySpriteDraw(orb, Projectile.Center - Main.screenPosition, null, Color.White, 0, origin, 1f, SpriteEffects.None);
        return false;
    }
}
