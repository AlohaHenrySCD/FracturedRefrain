using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

/// <summary>
/// Player-owned 15-second Grand Encore domain anchor projectile.
/// Synchronized natively across server and clients without custom packets:
/// activates <see cref="FerStarrySky"/>, rains wall-piercing homing starlight meteors every 14 frames,
/// renders the zero-haze silky gold-cyan boundary ring, and draws the 0.35s damage-transfer helix beam.
/// </summary>
public class PlayerStarryDomain : ModProjectile
{
    public const int DurationTicks = 900;
    public const float DomainRadius = 560f;
    protected virtual int Lifetime => DurationTicks;
    protected virtual float Radius => DomainRadius;
    protected virtual int MeteorRainInterval => 14;
    protected virtual float MeteorDetectRange => 1400f;
    protected virtual int MeteorType => ModContent.ProjectileType<PlayerStarryStream>();
    protected virtual Vector2 MeteorOffset() => new(Main.rand.NextFloat(-240f, 240f), Main.rand.NextFloat(-540f, -380f));

    protected virtual StarryEncorePlayer State(Player owner) => owner.GetModPlayer<StarryEncorePlayer>();

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime;
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.Kill();
            }

            return;
        }

        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            if (Main.myPlayer == Projectile.owner)
            {
                Projectile.Kill();
            }

            return;
        }

        Projectile.Center = owner.Center;

        float fadeIn = MathHelper.Clamp((Lifetime - Projectile.timeLeft) / 20f, 0f, 1f);
        float fadeOut = MathHelper.Clamp(Projectile.timeLeft / 25f, 0f, 1f);
        Projectile.localAI[0] = MathF.Min(fadeIn, fadeOut);
        Projectile.localAI[1] = MathF.Min(1f, Projectile.localAI[1] + 0.032f);

        Projectile.ai[0]++;
        if (Projectile.ai[0] >= MeteorRainInterval)
        {
            Projectile.ai[0] = 0f;
            if (Main.myPlayer == Projectile.owner)
            {
                TrySpawnHomingMeteor(owner);
            }
        }

        if (Main.netMode != NetmodeID.Server && Projectile.localAI[0] > 0.25f && Main.rand.NextBool(3))
        {
            float r = Radius * MathF.Sqrt(Main.rand.NextFloat());
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 pos = Projectile.Center + angle.ToRotationVector2() * r;
            int dustType = Main.rand.NextBool() ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
            Dust d = Dust.NewDustPerfect(
                pos,
                dustType,
                new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), Main.rand.NextFloat(-0.85f, -0.25f)),
                115,
                default,
                Main.rand.NextFloat(0.65f, 1.0f));
            d.noGravity = true;
        }
    }

    private void TrySpawnHomingMeteor(Player owner)
    {
        NPC target = null;
        float bestDistSq = MeteorDetectRange * MeteorDetectRange;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy(this))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(owner.Center, npc.Center);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                target = npc;
            }
        }

        if (target is null)
        {
            return;
        }

        Vector2 spawnPos = target.Center + MeteorOffset();
        Vector2 velocity = (target.Center - spawnPos).SafeNormalize(Vector2.UnitY) * 21f;
        int meteorDamage = Math.Max(1, Projectile.damage);

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            spawnPos,
            velocity,
            MeteorType,
            meteorDamage,
            2.5f,
            Projectile.owner,
            ai0: 0f,
            ai1: 1f,
            ai2: target.whoAmI + 1);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return false;
        }

        float alpha = Projectile.localAI[0];
        if (alpha <= 0.01f)
        {
            return false;
        }

        // Reduce opacity for multiplayer teammates so visibility stays clean during boss fights.
        float teammateMult = Projectile.owner == Main.myPlayer ? 1f : 0.45f;
        alpha *= teammateMult;

        float expandT = Projectile.localAI[1];
        float easedRadius = Radius * MathHelper.Lerp(0.75f, 1f, MathF.Min(1f, EaseOutBack(MathF.Min(1f, expandT * 1.4f))));

        Vector2 center = Projectile.Center - Main.screenPosition;
        float time = (float)Main.GameUpdateCount;

        Color outerCyanSilk = new Color(70, 200, 245, 0);
        Color innerGoldSilk = new Color(255, 232, 140, 0);
        Color outerTeal = new Color(62, 218, 206, 0);
        Color goldColor = new Color(248, 214, 126, 0);
        Color starWhite = new Color(244, 248, 255, 0);

        DrawBoundaryRing(center, easedRadius, time, alpha, outerCyanSilk, innerGoldSilk);
        DrawDomainMotes(center, easedRadius, time, alpha, outerTeal, starWhite, goldColor);
        DrawDomainMeteors(center, easedRadius, alpha, outerTeal, goldColor);

        if (expandT < 1f && ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float ease = 1f - MathF.Pow(1f - expandT, 3f);
            float maxScale = (Radius * 2f) / shockTex.Width;
            float waveScale = MathHelper.Lerp(0.18f, maxScale, ease);
            float fade = (1f - expandT) * (1f - expandT * 0.3f) * teammateMult;

            Main.EntitySpriteDraw(shockTex, center, null, outerTeal * (0.72f * fade), 0f, shockOrigin, waveScale, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(shockTex, center, null, goldColor * (0.62f * fade), 0f, shockOrigin, waveScale * 0.94f, SpriteEffects.None, 0);
        }

        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            StarryEncorePlayer modPlayer = State(owner);
            if (modPlayer.TransferLineTimer > 0)
            {
                DrawTransferHelixBeam(owner.Center - Main.screenPosition, modPlayer.TransferLineTargetPos - Main.screenPosition, modPlayer.TransferLineTimer / 22f);
            }
        }

        return false;
    }

    private static void DrawBoundaryRing(
        Vector2 center,
        float radius,
        float time,
        float alpha,
        Color outerCyanSilk,
        Color innerGoldSilk)
    {
        const int segs = 120;
        float stepAng = MathHelper.TwoPi / segs;

        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beamTex))
        {
            Rectangle beamSlice = new(32, 0, Math.Max(1, beamTex.Width - 64), beamTex.Height);
            Vector2 beamOrigin = new(0f, beamSlice.Height * 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float ang0 = i * stepAng;
                float ang1 = (i + 1) * stepAng;
                float wobble0 = 1f + 0.013f * MathF.Sin(ang0 * 5f + time * 0.028f);
                float wobble1 = 1f + 0.013f * MathF.Sin(ang1 * 5f + time * 0.028f);

                Vector2 p0 = center + ang0.ToRotationVector2() * (radius * wobble0);
                Vector2 p1 = center + ang1.ToRotationVector2() * (radius * wobble1);
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.1f)
                {
                    continue;
                }

                float segRot = diff.ToRotation();
                float midAng = ang0 + stepAng * 0.5f;
                float shimmer = 0.55f + 0.45f * MathF.Sin(midAng * 7f - time * 0.045f);
                float scaleX = (segLen + 0.6f) / beamSlice.Width;

                Main.EntitySpriteDraw(beamTex, p0, beamSlice, outerCyanSilk * (0.34f * shimmer * alpha), segRot, beamOrigin, new Vector2(scaleX, 0.24f), SpriteEffects.None, 0);
                Main.EntitySpriteDraw(beamTex, p0, beamSlice, innerGoldSilk * (0.50f * shimmer * alpha), segRot, beamOrigin, new Vector2(scaleX, 0.11f), SpriteEffects.None, 0);
            }
        }
        else if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;
            float outerScaleY = 10f / bloomTex.Height;
            float innerScaleY = 4.4f / bloomTex.Height;

            for (int i = 0; i < segs; i++)
            {
                float ang0 = i * stepAng;
                float ang1 = (i + 1) * stepAng;
                Vector2 p0 = center + ang0.ToRotationVector2() * radius;
                Vector2 p1 = center + ang1.ToRotationVector2() * radius;
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.1f)
                {
                    continue;
                }

                Vector2 midPos = (p0 + p1) * 0.5f;
                float segRot = diff.ToRotation();
                float shimmer = 0.55f + 0.45f * MathF.Sin((ang0 + stepAng * 0.5f) * 7f - time * 0.045f);
                float scaleX = (segLen * 1.45f) / bloomTex.Width;

                Main.EntitySpriteDraw(bloomTex, midPos, null, outerCyanSilk * (0.34f * shimmer * alpha), segRot, bloomOrigin, new Vector2(scaleX, outerScaleY), SpriteEffects.None, 0);
                Main.EntitySpriteDraw(bloomTex, midPos, null, innerGoldSilk * (0.50f * shimmer * alpha), segRot, bloomOrigin, new Vector2(scaleX, innerScaleY), SpriteEffects.None, 0);
            }
        }
    }

    private static void DrawDomainMotes(
        Vector2 center,
        float radius,
        float time,
        float alpha,
        Color outerTeal,
        Color starWhite,
        Color goldColor)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star4Tex))
        {
            return;
        }

        Vector2 starOrigin = star4Tex.Size() * 0.5f;
        const int starCount = 34;
        for (int i = 0; i < starCount; i++)
        {
            float baseAngle = i * 2.399963f;
            float radialFrac = 0.22f + 0.72f * MathF.Sqrt((i + 0.5f) / starCount);
            float orbitSpeed = 0.00045f + ((i * 37) % 13) * 0.00007f;
            float angle = baseAngle + time * orbitSpeed;
            Vector2 starPos = center + angle.ToRotationVector2() * (radius * radialFrac);

            float twinkleSpeed = 0.020f + ((i * 53) % 11) * 0.0025f;
            float phase = i * 1.6180339f;
            float twinkle = 0.5f + 0.5f * MathF.Sin(time * twinkleSpeed * 2.2f + phase);
            float starScale = MathHelper.Lerp(0.055f, 0.19f, twinkle * twinkle);
            float starAlpha = (0.20f + 0.55f * twinkle) * alpha;

            Color starColor = (i % 3) switch
            {
                0 => outerTeal,
                1 => starWhite,
                _ => goldColor
            };

            Main.EntitySpriteDraw(
                star4Tex,
                starPos,
                null,
                starColor * starAlpha,
                (i % 2 == 0 ? 1f : -1f) * time * 0.0025f + phase,
                starOrigin,
                starScale,
                SpriteEffects.None,
                0);
        }
    }

    private static void DrawDomainMeteors(
        Vector2 center,
        float radius,
        float alpha,
        Color outerTeal,
        Color goldColor)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D meteorTex))
        {
            return;
        }

        Vector2 meteorOrigin = meteorTex.Size() * 0.5f;
        const int meteorCount = 3;
        const uint activeTicks = 28u;
        float maxRadiusSq = radius * radius * 0.90f * 0.90f;

        for (int m = 0; m < meteorCount; m++)
        {
            uint period = (uint)(92 + m * 13);
            uint rawTick = Main.GameUpdateCount + (uint)(m * 39);
            uint cycleIndex = rawTick / period;
            uint cycleTick = rawTick % period;
            if (cycleTick >= activeTicks)
            {
                continue;
            }

            float progress = cycleTick / (float)activeTicks;
            uint seed = cycleIndex * 31u + (uint)m * 97u + 17u;
            float h1 = Hash01(seed);
            float h2 = Hash01(seed ^ 0x9E3779B9u);
            float h3 = Hash01(seed + 131u);

            float velAngle = MathHelper.Pi * (0.18f + 0.64f * h1) + (h3 > 0.5f ? MathHelper.Pi : 0f);
            Vector2 dir = velAngle.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);

            float chordOffset = MathHelper.Lerp(-0.66f * radius, 0.66f * radius, h2);
            float halfChord = MathF.Sqrt(Math.Max(0f, radius * radius * 0.84f * 0.84f - chordOffset * chordOffset));
            if (halfChord < 40f)
            {
                continue;
            }

            float headDist = MathHelper.Lerp(-halfChord, halfChord, progress);
            Vector2 localPos = perp * chordOffset + dir * headDist;
            if (localPos.LengthSquared() > maxRadiusSq)
            {
                continue;
            }

            float envelope = MathF.Sin(progress * MathHelper.Pi);
            Color meteorColor = m % 2 == 0 ? outerTeal : goldColor;
            Vector2 meteorScale = new Vector2(0.36f, 0.24f) * (0.75f + 0.25f * envelope);

            Main.EntitySpriteDraw(
                meteorTex,
                center + localPos,
                null,
                meteorColor * (0.78f * envelope * alpha),
                velAngle,
                meteorOrigin,
                meteorScale,
                SpriteEffects.None,
                0);
        }
    }

    private static void DrawTransferHelixBeam(Vector2 start, Vector2 end, float alpha)
    {
        Vector2 diff = end - start;
        float length = diff.Length();
        if (length < 4f)
        {
            return;
        }

        float rotation = diff.ToRotation();
        Vector2 dir = diff / length;
        Vector2 perp = new(-dir.Y, dir.X);
        Color tealColor = new Color(54, 198, 188, 0);
        Color goldColor = new Color(248, 214, 126, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beamTex))
        {
            Vector2 beamOrigin = new(0f, beamTex.Height * 0.5f);
            float lengthScale = length / beamTex.Width;
            Main.EntitySpriteDraw(beamTex, start, null, tealColor * (0.75f * alpha), rotation, beamOrigin, new Vector2(lengthScale, 0.36f * (0.6f + 0.4f * alpha)), SpriteEffects.None, 0);
            Main.EntitySpriteDraw(beamTex, start, null, goldColor * (0.85f * alpha), rotation, beamOrigin, new Vector2(lengthScale, 0.16f * alpha), SpriteEffects.None, 0);
        }

        // Double-helix starlight nodes along the transfer tether
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;
            float phase = (float)Main.GameUpdateCount * 0.35f;
            const int nodes = 10;
            for (int i = 0; i <= nodes; i++)
            {
                float t = i / (float)nodes;
                float amp = MathF.Sin(t * MathHelper.Pi) * 14f;
                float wave = MathF.Sin(t * MathHelper.TwoPi * 1.5f - phase) * amp;
                Vector2 basePt = Vector2.Lerp(start, end, t);

                Main.EntitySpriteDraw(bloomTex, basePt + perp * wave, null, tealColor * (0.58f * alpha), 0f, bloomOrigin, 0.08f, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(bloomTex, basePt - perp * wave, null, goldColor * (0.62f * alpha), 0f, bloomOrigin, 0.08f, SpriteEffects.None, 0);
            }
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D starTex))
        {
            Vector2 starOrigin = starTex.Size() * 0.5f;
            float starScale = 0.15f + 0.07f * alpha;
            float starRot = (1f - alpha) * 1.1f;
            Main.EntitySpriteDraw(starTex, start, null, tealColor * (0.88f * alpha), starRot, starOrigin, starScale, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(starTex, end, null, goldColor * (0.92f * alpha), -starRot, starOrigin, starScale, SpriteEffects.None, 0);
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private static float Hash01(uint seed)
    {
        uint x = seed;
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return (x & 0x00FFFFFFu) / 16777215f;
    }
}
