using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

// The bottle carries the visible gesture only. Input and release stay with its owner.
public sealed class ShakingSoda : ModProjectile
{
    public override void SetStaticDefaults() => ProjectileID.Sets.DontCancelChannelOnKill[Type] = true;

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 28;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead ||
            (Projectile.owner == Main.myPlayer && !player.GetModPlayer<MarbleSodaPlayer>().Shaking))
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;
        bool ready = ++Projectile.ai[0] >= MarbleSodaPlayer.ShakeTicks;
        if (Main.netMode == NetmodeID.Server)
            return;

        float shake = ready ? 0f : MathF.Sin(Projectile.ai[0] * 0.6f);
        Vector2 grip = player.MountedCenter + new Vector2(player.direction * 15, (-4 + shake * 5) * player.gravDir);
        Projectile.Center = grip;
        Projectile.rotation = player.direction * (0.3f + shake * 0.32f) + (player.gravDir < 0 ? MathHelper.Pi : 0f);
        if (player.itemAnimation == 0)
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                -player.direction * (MathHelper.PiOver2 + 0.18f - shake * 0.3f));
    }

    // Leave the initial use animation to Terraria.
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Main.player[Projectile.owner].itemAnimation != 0)
            return false;

        float age = Projectile.ai[0];
        float pressure = Math.Min(age / MarbleSodaPlayer.ShakeTicks, 1f);
        bool ready = age >= MarbleSodaPlayer.ShakeTicks;
        Vector2 neck = Projectile.Center - Main.screenPosition - Vector2.UnitY.RotatedBy(Projectile.rotation) * 13;
        float gravity = Main.player[Projectile.owner].gravDir;
        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D bubble))
        {
            // Staggered bubbles stay attached to the moving bottle, without a particle stream on long holds.
            int count = ready ? 5 : 1 + (int)(pressure * 3);
            for (int i = 0; i < count; i++)
            {
                float t = (age + i * 7) % 18 / 18f;
                float sway = MathF.Sin(i * 2f + t * 4f) * (3f + 4f * t);
                Vector2 p = neck + new Vector2(sway, -gravity * (2 + t * (11 + pressure * 9)));
                float size = (4f + 4f * pressure - i % 3) / bubble.Width;
                Main.EntitySpriteDraw(bubble, p, null, new Color(127, 220, 252, 208) * (1 - t * t),
                    0f, bubble.Size() / 2, size, SpriteEffects.None);
            }
        }
        if (ready)
        {
            lightColor = Color.Lerp(lightColor, Color.White, 0.55f);
            if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D sparkle))
            {
                float elapsed = age - MarbleSodaPlayer.ShakeTicks;
                float size = 27 + 16 * Math.Max(0f, 1f - elapsed / 8f) + 3 * MathF.Cos(elapsed * 0.16f);
                Main.EntitySpriteDraw(sparkle, neck, null, new Color(187, 246, 255, 0),
                    0.45f, sparkle.Size() / 2, size / sparkle.Width, SpriteEffects.None);
            }
        }
        return true;
    }
}
