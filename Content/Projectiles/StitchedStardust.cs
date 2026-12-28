using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

// Independent type and texture, with the same six local-immunity pulses.
public sealed class StitchedStardust : PlayerStarryBlast
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.DamageType = DamageClass.Summon;
    }

    public override void OnSpawn(IEntitySource source)
    {
        // Only the opening waltz comes from item use. Other blasts inherit Kalton damage.
        if (source is EntitySource_ItemUse && Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            float summon = owner.GetTotalDamage(DamageClass.Summon).ApplyTo(NightWatchRules.KaltonDamage);
            Projectile.originalDamage = Projectile.damage = NightWatchRules.OpeningDamage(summon);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Reduce ordinary waltzes, including the opening cast. Keep both break bursts intact.
        if (Projectile.ai[0] <= DefaultRadius)
            modifiers.SourceDamage *= .65f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner == Main.myPlayer)
            target.GetGlobalNPC<NightWatchMark>().Refresh();
    }

    public override void AI()
    {
        if (Projectile.owner == Main.myPlayer)
            base.AI();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        bool mine = Projectile.owner == Main.myPlayer;
        float life = MathHelper.Clamp(Projectile.timeLeft / (float)TotalDuration, 0f, 1f);
        float radius = Projectile.ai[0] > 0f ? Projectile.ai[0] : DefaultRadius;
        Vector2 center = Projectile.Center - Main.screenPosition;
        Color gold = new(255, 221, 120, 96);
        if (mine)
            DrawImpact(center, radius, life, new Color(62, 218, 206, 96), gold, (1f - life) * MathHelper.Pi * 1.35f);

        if ((!mine || Projectile.ai[1] == 1) && ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak))
        {
            // Place the transparent tail at the hit so overlapping rays leave the target visible.
            Vector2 origin = new(0f, streak.Height * .5f);
            Color glow = gold * (life * (mine ? .32f : .16f));
            float length = radius * (1f - life * .6f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathHelper.PiOver4 + (1 - life) * .35f;
                Vector2 size = new(length * (i % 2 == 0 ? 1f : .55f), 2f + life * 5f);
                Main.EntitySpriteDraw(streak, center, null, glow, angle, origin, size / streak.Size(), SpriteEffects.None);
            }
        }
        return false;
    }

    // The stitched wave and up to five Kaltons can burst together. Keep the two expanding
    // rings but share a single dim flare per impact instead of stacking white cores.
    internal static void DrawImpact(Vector2 center, float radius, float life, Color outer, Color core, float rotation,
        bool isWave = false)
    {
        float progress = 1f - life;
        float fade = life * MathF.Min(1f, isWave ? progress * 5f + .35f : progress * 6f + .25f);
        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D ring))
        {
            float diameter = radius * 2f;
            float wave = MathHelper.Lerp(46f, diameter, 1f - life * life * life);
            float echo = MathHelper.Lerp(26f, diameter * (isWave ? .88f : .86f), MathF.Min(1f, progress * 1.18f));
            Vector2 origin = ring.Size() * .5f;
            Main.EntitySpriteDraw(ring, center, null, outer * (.28f * fade), 0f,
                origin, new Vector2(wave) / ring.Size(), SpriteEffects.None);
            Main.EntitySpriteDraw(ring, center, null, new Color(248, 214, 126, 96) * (.22f * fade), 0f,
                origin, new Vector2(echo) / ring.Size(), SpriteEffects.None);
        }
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star))
        {
            float pulse = MathF.Sin(progress * MathHelper.Pi);
            float size = radius * (isWave ? 1.15f * (.50f + .40f * pulse) : .55f + .45f * pulse);
            Main.EntitySpriteDraw(star, center, null, core * (.16f * fade), rotation,
                star.Size() * .5f, new Vector2(size) / star.Size(), SpriteEffects.None);
        }
    }
}
