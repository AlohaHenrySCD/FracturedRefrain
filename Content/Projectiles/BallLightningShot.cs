using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class BallLightningShot : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.timeLeft = 120;
        Projectile.penetrate = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(2))
            Dust.NewDustPerfect(Projectile.Center, DustID.Electric, -Projectile.velocity * 0.08f, Scale: 0.45f).noGravity = true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        LoongArc.Chain(Projectile, target);

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 step = Projectile.velocity.SafeNormalize(Vector2.UnitX) * 5f;
        for (int i = 3; i >= 1; i--)
        {
            float alpha = 0.22f * (4 - i) / 3f;
            Main.EntitySpriteDraw(tex, Projectile.Center - step * i - Main.screenPosition, null,
                new Color(140, 235, 255, 0) * alpha, Projectile.rotation, origin, 0.85f - i * 0.14f, SpriteEffects.None);
        }
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null,
            Color.White, Projectile.rotation, origin, 0.9f, SpriteEffects.None);
        return false;
    }
}
