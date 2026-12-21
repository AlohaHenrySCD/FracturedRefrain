using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

/// <summary>
/// High-frequency 6-hit wide-area true-damage starry waltz explosion triggered by
/// <see cref="PlayerKalton"/> combos, Grand Encore bursts, and protective damage transfers.
/// </summary>
public sealed class PlayerStarryBlast : ModProjectile
{
    public const int TotalDuration = 24;
    public const float DefaultRadius = 210f;

    private float BlastRadius => Projectile.ai[0] > 0f ? Projectile.ai[0] : DefaultRadius;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4;
        Projectile.timeLeft = TotalDuration;
    }

    public override void ModifyDamageHitbox(ref Rectangle hitbox)
    {
        int r = (int)BlastRadius;
        hitbox = new Rectangle((int)Projectile.Center.X - r, (int)Projectile.Center.Y - r, r * 2, r * 2);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 99999;
        modifiers.DefenseEffectiveness *= 0f;
    }

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;

        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            SoundEngine.PlaySound(SoundID.Item25 with { Volume = 0.62f, Pitch = 0.28f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item28 with { Volume = 0.36f, Pitch = 0.40f }, Projectile.Center);

            const int ringCount = 20;
            float burstSpeed = BlastRadius / 34f;
            for (int i = 0; i < ringCount; i++)
            {
                float angle = MathHelper.TwoPi * i / ringCount;
                Vector2 dir = angle.ToRotationVector2();
                int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + dir * 16f,
                    dustType,
                    dir * burstSpeed * Main.rand.NextFloat(0.75f, 1.25f),
                    75,
                    default,
                    Main.rand.NextFloat(0.95f, 1.35f));
                d.noGravity = true;
            }
        }

        Lighting.AddLight(Projectile.Center, 0.35f, 0.78f, 0.72f);

        if (Projectile.timeLeft % 3 == 0)
        {
            Vector2 offset = Main.rand.NextVector2Circular(BlastRadius * 0.45f, BlastRadius * 0.45f);
            int dustType = Main.rand.NextBool() ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
            Dust spark = Dust.NewDustPerfect(
                Projectile.Center + offset,
                dustType,
                offset.SafeNormalize(Vector2.UnitY) * Main.rand.NextFloat(1.2f, 3.0f),
                85,
                default,
                Main.rand.NextFloat(0.8f, 1.15f));
            spark.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float progress = MathHelper.Clamp(1f - Projectile.timeLeft / (float)TotalDuration, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - progress, 3f);
        float fade = (1f - progress) * MathF.Min(1f, progress * 6f + 0.25f);
        Vector2 center = Projectile.Center - Main.screenPosition;

        Color peacockTeal = new Color(62, 218, 206, 0);
        Color warmGold = new Color(248, 214, 126, 0);
        Color softWhite = new Color(246, 250, 255, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            float bloomScale = (BlastRadius * 1.15f / bloomTex.Width) * (0.45f + 0.55f * ease);
            Main.EntitySpriteDraw(
                bloomTex,
                center,
                null,
                peacockTeal * (0.28f * fade),
                0f,
                bloomTex.Size() * 0.5f,
                bloomScale,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float maxScale = (BlastRadius * 2f) / shockTex.Width;
            float ringScale1 = MathHelper.Lerp(0.18f, maxScale, ease);
            float ringScale2 = MathHelper.Lerp(0.10f, maxScale * 0.86f, MathF.Min(1f, progress * 1.18f));

            Main.EntitySpriteDraw(
                shockTex,
                center,
                null,
                peacockTeal * (0.78f * fade),
                0f,
                shockOrigin,
                ringScale1,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                shockTex,
                center,
                null,
                warmGold * (0.72f * fade),
                0f,
                shockOrigin,
                ringScale2,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                shockTex,
                center,
                null,
                softWhite * (0.45f * fade),
                0f,
                shockOrigin,
                ringScale1 * 0.92f,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
        {
            Vector2 starOrigin = star8Tex.Size() * 0.5f;
            float starScale = (BlastRadius / star8Tex.Width) * (0.55f + 0.45f * MathF.Sin(progress * MathHelper.Pi));
            float rot = progress * MathHelper.Pi * 1.35f;

            Main.EntitySpriteDraw(
                star8Tex,
                center,
                null,
                warmGold * (0.84f * fade),
                rot,
                starOrigin,
                starScale,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                star8Tex,
                center,
                null,
                softWhite * (0.75f * fade),
                -rot * 0.7f,
                starOrigin,
                starScale * 0.62f,
                SpriteEffects.None,
                0);
        }

        return false;
    }
}
