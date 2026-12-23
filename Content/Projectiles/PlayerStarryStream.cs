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
/// Two-phase wall-piercing homing starwave shockwave:
/// Phase 0 (ai[0] == 0): curves smoothly onto targets within 1400px as a wide cobalt-gold Van Gogh starwave.
/// Phase 1 (ai[0] >= 1): freezes in place for 16 updates (4 independent true-damage splash hits).
/// ai[1] >= 1 marks Grand Encore empowerment (250px splash radius vs 190px normal).
/// ai[2] stores preferred NPC.whoAmI + 1 (0 = auto-acquire closest target).
/// </summary>
public class PlayerStarryStream : ModProjectile
{
    protected virtual float HomingRange => 1400f;
    protected virtual float TurnRate => Projectile.localAI[0] < 8f ? 0.14f : 0.30f;
    private const int SplashUpdates = 16;

    private bool IsSplashPhase => Projectile.ai[0] >= 1f;
    private bool IsEncore => Projectile.ai[1] >= 1f;
    private float SplashRadius => IsEncore ? 250f : 190f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4;
        Projectile.extraUpdates = 1;
        Projectile.timeLeft = 240;
    }

    public override void ModifyDamageHitbox(ref Rectangle hitbox)
    {
        if (!IsSplashPhase)
        {
            return;
        }

        int r = (int)SplashRadius;
        hitbox = new Rectangle((int)Projectile.Center.X - r, (int)Projectile.Center.Y - r, r * 2, r * 2);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 99999;
        modifiers.DefenseEffectiveness *= 0f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsSplashPhase)
        {
            return;
        }

        Projectile.ai[0] = 1f;
        Projectile.velocity = Vector2.Zero;
        Projectile.timeLeft = SplashUpdates;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        if (IsSplashPhase)
        {
            UpdateSplashPhase();
            return;
        }

        UpdateFlightPhase();
    }

    private void UpdateFlightPhase()
    {
        Projectile.localAI[0]++;
        NPC target = FindHomingTarget();

        float targetSpeed = IsEncore ? 26f : 23f;
        if (target is not null)
        {
            Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * targetSpeed;
            // Start with a gentle turn for a graceful curved arc, then tighten rapidly for reliable lock-on.
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, TurnRate);
            if (Projectile.velocity.LengthSquared() > 0.01f)
            {
                Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) *
                    MathHelper.Lerp(Projectile.velocity.Length(), targetSpeed, 0.25f);
            }
        }
        else if (Projectile.velocity.LengthSquared() > 0.01f)
        {
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) *
                MathHelper.Lerp(Projectile.velocity.Length(), 22f, 0.12f);
        }

        if (Projectile.velocity.LengthSquared() > 0.01f)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
        }

        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(Projectile.Center, 0.24f, 0.68f, 0.66f);
            if (Main.rand.NextBool(IsEncore ? 2 : 3))
            {
                int dustType = Main.rand.NextBool(3) ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                    dustType,
                    -Projectile.velocity * 0.12f,
                    90,
                    default,
                    Main.rand.NextFloat(0.75f, 1.05f));
                d.noGravity = true;
            }
        }
    }

    private void UpdateSplashPhase()
    {
        if (Projectile.timeLeft > SplashUpdates)
        {
            Projectile.timeLeft = SplashUpdates;
        }

        Projectile.velocity = Vector2.Zero;

        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        if (Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            SoundEngine.PlaySound(SoundID.Item105 with { Volume = 0.35f, Pitch = -0.25f, PitchVariance = 0.25f }, Projectile.Center);

            int count = IsEncore ? 16 : 10;
            float speedScale = SplashRadius / 48f;
            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count + Main.rand.NextFloat(-0.15f, 0.15f);
                Vector2 dir = angle.ToRotationVector2();
                int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + dir * 10f,
                    dustType,
                    dir * speedScale * Main.rand.NextFloat(0.7f, 1.2f),
                    85,
                    default,
                    Main.rand.NextFloat(0.85f, 1.2f));
                d.noGravity = true;
            }
        }

        Lighting.AddLight(Projectile.Center, 0.36f, 0.78f, 0.74f);
    }

    protected virtual NPC FindHomingTarget()
    {
        float maxDistSq = HomingRange * HomingRange;
        int preferredIdx = (int)Projectile.ai[2] - 1;
        if ((uint)preferredIdx < Main.maxNPCs)
        {
            NPC preferred = Main.npc[preferredIdx];
            if (preferred.CanBeChasedBy(this)
                && Vector2.DistanceSquared(Projectile.Center, preferred.Center) <= maxDistSq)
            {
                return preferred;
            }
        }

        NPC closest = null;
        float bestDistSq = maxDistSq;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy(this))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                closest = npc;
            }
        }

        return closest;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (IsSplashPhase)
        {
            DrawSplashPreDraw();
            return false;
        }

        DrawCometPreDraw();
        return false;
    }

    private void DrawCometPreDraw()
    {
        Color cobaltCyan = new Color(42, 178, 245, 0);
        Color radiantGold = new Color(255, 224, 128, 0);
        Color moonlightWhite = new Color(245, 250, 255, 0);

        Vector2 halfSize = Projectile.Size * 0.5f;
        int trailLen = Projectile.oldPos.Length;

        bool hasShock = ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex);
        bool hasStreak = ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streakTex);
        bool hasBloom = ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex);

        float baseWaveScale = IsEncore ? 0.36f : 0.26f;
        float flankOffset = IsEncore ? 22f : 16f;

        // Flanking wide painterly Van Gogh star-tails along the trail
        if (hasStreak)
        {
            Vector2 streakOrigin = streakTex.Size() * 0.5f;
            for (int i = trailLen - 1; i >= 0; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                {
                    continue;
                }

                float t = 1f - i / (float)trailLen;
                float rot = Projectile.oldRot[i] != 0f ? Projectile.oldRot[i] : Projectile.rotation;
                Vector2 centerPos = Projectile.oldPos[i] + halfSize - Main.screenPosition;
                Vector2 perp = (rot + MathHelper.PiOver2).ToRotationVector2();
                float lateral = flankOffset * (0.45f + 0.55f * t);

                Vector2 wideScale = new Vector2(0.28f + 0.18f * t, 0.24f + 0.16f * t) * (IsEncore ? 1.24f : 1f);
                Color outerTailColor = Color.Lerp(cobaltCyan, radiantGold, t * (IsEncore ? 0.55f : 0.30f));

                Main.EntitySpriteDraw(streakTex, centerPos + perp * lateral, null, outerTailColor * (0.34f * t * t), rot, streakOrigin, wideScale * 0.86f, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(streakTex, centerPos - perp * lateral, null, outerTailColor * (0.34f * t * t), rot, streakOrigin, wideScale * 0.86f, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(streakTex, centerPos, null, radiantGold * (0.42f * t * t), rot, streakOrigin, wideScale * new Vector2(1.05f, 0.78f), SpriteEffects.None, 0);
            }
        }

        // 5 cascading elliptical shockwave crescent layers along oldPos
        if (hasShock)
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            const int waveLayers = 5;
            for (int layer = waveLayers - 1; layer >= 0; layer--)
            {
                int idx = Math.Min(trailLen - 1, layer * 2);
                Vector2 worldPos = Projectile.oldPos[idx];
                if (worldPos == Vector2.Zero)
                {
                    if (layer > 0)
                    {
                        continue;
                    }

                    worldPos = Projectile.position;
                }

                float t = 1f - layer / (float)waveLayers;
                Vector2 drawPos = worldPos + halfSize - Main.screenPosition;
                float rot = Projectile.oldRot[idx] != 0f ? Projectile.oldRot[idx] : Projectile.rotation;
                float waveScale = baseWaveScale * MathHelper.Lerp(0.42f, 1.0f, t);
                Vector2 crescentScale = new Vector2(0.55f, 1.35f) * waveScale;

                // Outer cobalt-cyan bow wave
                Main.EntitySpriteDraw(
                    shockTex,
                    drawPos,
                    null,
                    cobaltCyan * (0.58f * t),
                    rot,
                    shockOrigin,
                    crescentScale,
                    SpriteEffects.None,
                    0);

                // Middle radiant-gold surge wave
                Main.EntitySpriteDraw(
                    shockTex,
                    drawPos + rot.ToRotationVector2() * (4f * t),
                    null,
                    radiantGold * (0.56f * t * t),
                    rot,
                    shockOrigin,
                    crescentScale * 0.84f,
                    SpriteEffects.None,
                    0);

                // Inner moonlight-white crest highlight on front layers
                if (layer <= 1)
                {
                    Main.EntitySpriteDraw(
                        shockTex,
                        drawPos + rot.ToRotationVector2() * (7f * t),
                        null,
                        moonlightWhite * (0.55f * t),
                        rot,
                        shockOrigin,
                        crescentScale * 0.66f,
                        SpriteEffects.None,
                        0);
                }
            }
        }

        Vector2 headPos = Projectile.Center - Main.screenPosition;
        if (hasBloom)
        {
            Main.EntitySpriteDraw(
                bloomTex,
                headPos,
                null,
                cobaltCyan * 0.42f,
                0f,
                bloomTex.Size() * 0.5f,
                IsEncore ? 0.38f : 0.28f,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                bloomTex,
                headPos,
                null,
                radiantGold * 0.46f,
                0f,
                bloomTex.Size() * 0.5f,
                IsEncore ? 0.24f : 0.18f,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
        {
            Vector2 starOrigin = star8Tex.Size() * 0.5f;
            float starScale = IsEncore ? 0.24f : 0.18f;
            float spin = (float)Main.GameUpdateCount * 0.14f + Projectile.identity;

            Main.EntitySpriteDraw(
                star8Tex,
                headPos,
                null,
                radiantGold * 0.88f,
                spin,
                starOrigin,
                starScale,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                star8Tex,
                headPos,
                null,
                moonlightWhite * 0.90f,
                -spin * 0.65f,
                starOrigin,
                starScale * 0.60f,
                SpriteEffects.None,
                0);
        }
    }

    private void DrawSplashPreDraw()
    {
        float progress = MathHelper.Clamp(1f - Projectile.timeLeft / (float)SplashUpdates, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - progress, 3f);
        float fade = (1f - progress) * MathF.Min(1f, progress * 5f + 0.35f);
        Vector2 center = Projectile.Center - Main.screenPosition;

        Color cobaltCyan = new Color(42, 178, 245, 0);
        Color warmGold = new Color(255, 224, 128, 0);
        Color softWhite = new Color(245, 250, 255, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            float bloomScale = (SplashRadius * 0.95f / bloomTex.Width) * (0.45f + 0.55f * ease);
            Main.EntitySpriteDraw(
                bloomTex,
                center,
                null,
                (IsEncore ? warmGold : cobaltCyan) * (0.28f * fade),
                0f,
                bloomTex.Size() * 0.5f,
                bloomScale,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float maxScale = (SplashRadius * 2f) / shockTex.Width;
            float ringScale1 = MathHelper.Lerp(0.18f, maxScale, ease);
            float ringScale2 = MathHelper.Lerp(0.10f, maxScale * 0.88f, MathF.Min(1f, progress * 1.18f));

            Main.EntitySpriteDraw(
                shockTex,
                center,
                null,
                cobaltCyan * (0.80f * fade),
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
                softWhite * (0.44f * fade),
                0f,
                shockOrigin,
                ringScale1 * 0.93f,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
        {
            Vector2 starOrigin = star8Tex.Size() * 0.5f;
            float starScale = (SplashRadius * 1.15f / star8Tex.Width) * (0.50f + 0.40f * MathF.Sin(progress * MathHelper.Pi));
            float rot = progress * MathHelper.Pi * 1.05f + Projectile.identity;

            Main.EntitySpriteDraw(
                star8Tex,
                center,
                null,
                (IsEncore ? warmGold : cobaltCyan) * (0.80f * fade),
                rot,
                starOrigin,
                starScale,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                star8Tex,
                center,
                null,
                softWhite * (0.72f * fade),
                -rot * 0.65f,
                starOrigin,
                starScale * 0.58f,
                SpriteEffects.None,
                0);
        }
    }
}
