using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.UI;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Events;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Content.NPCs;

public sealed partial class Fer : ModNPC
{
    private void UpdateClientVisualState(bool hasActiveDomainActivity)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && encoreTimer > 1)
        {
            encoreTimer--;
        }

        if (pokeShakeTimer > 0)
        {
            pokeShakeTimer--;
        }

        if (transferBeamTimer > 0)
        {
            transferBeamTimer--;
        }

        if (retreatEnterAnimTimer > 0)
        {
            retreatEnterAnimTimer--;
        }

        if (retreatExitAnimTimer > 0)
        {
            retreatExitAnimTimer--;
        }

        bool encoreActive = encoreTimer > 0 && !IsRetreating && !NPC.IsShimmerVariant;
        if (encoreActive && !wasEncoreActiveClient)
        {
            string shoutKey = Main.rand.NextBool()
                ? "Mods.FracturedRefrain.NPCs.Fer.Dialogue.EncoreShout_1"
                : "Mods.FracturedRefrain.NPCs.Fer.Dialogue.EncoreShout_2";

            CombatText.NewText(
                new Rectangle((int)NPC.position.X, (int)NPC.position.Y - 14, NPC.width, NPC.height),
                new Color(128, 240, 224),
                Language.GetTextValue(shoutKey),
                dramatic: true);

            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.72f, Pitch = 0.22f }, NPC.Center);
            SpawnEncoreBurstDust();
        }
        wasEncoreActiveClient = encoreActive;

        if (!clientStateInitialized)
        {
            prevClientRetreatState = retreatState;
            if (retreatState != 0)
            {
                lastRetreatKind = retreatState;
            }
            prevClientEncoreTimer = encoreTimer;
            visualDomainRadius = CurrentDomainRadius;
            _encoreVisualBlend = encoreActive ? 1f : 0f;
            clientStateInitialized = true;
        }
        else
        {
            if (prevClientEncoreTimer <= 0 && encoreTimer > 0 && !IsRetreating && !NPC.IsShimmerVariant)
            {
                encoreWaveProgress = 0f;
            }
            prevClientEncoreTimer = encoreTimer;

            if (retreatState != prevClientRetreatState)
            {
                if (prevClientRetreatState == 0 && retreatState != 0)
                {
                    retreatEnterAnimTimer = 26;
                    retreatExitAnimTimer = 0;
                    lastRetreatKind = retreatState;
                    SpawnRetreatTransitionVisuals(emerging: false, retreatState);
                }
                else if (prevClientRetreatState != 0 && retreatState == 0)
                {
                    retreatExitAnimTimer = 18;
                    retreatEnterAnimTimer = 0;
                    SpawnRetreatTransitionVisuals(emerging: true, lastRetreatKind);
                }
                else if (retreatState != 0)
                {
                    lastRetreatKind = retreatState;
                }

                prevClientRetreatState = retreatState;
            }
        }

        if (encoreWaveProgress < 1f)
        {
            encoreWaveProgress = Math.Min(1f, encoreWaveProgress + 0.032f);
        }

        visualDomainRadius = MathHelper.Lerp(visualDomainRadius, CurrentDomainRadius, 0.08f);
        _encoreVisualBlend = MathHelper.Lerp(_encoreVisualBlend, encoreActive ? 1f : 0f, 0.06f);

        if (IsRetreating || NPC.IsShimmerVariant)
        {
            clientDomainActive = false;
            domainAlpha = MathHelper.Lerp(domainAlpha, 0f, 0.12f);
            return;
        }

        bool domainShouldShow = hasActiveDomainActivity || encoreTimer > 0;
        clientDomainActive = domainShouldShow;
        float targetAlpha = domainShouldShow ? 1f : 0f;
        domainAlpha = MathHelper.Lerp(domainAlpha, targetAlpha, targetAlpha > domainAlpha ? 0.06f : 0.04f);

        if (domainAlpha > 0.25f)
        {
            int chance = encoreTimer > 0 ? 4 : 11;
            if (Main.rand.NextBool(chance))
            {
                float radius = visualDomainRadius * MathF.Sqrt(Main.rand.NextFloat());
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 pos = NPC.Center + angle.ToRotationVector2() * radius;
                int dustType = (encoreTimer > 0 && Main.rand.NextBool(2)) || Main.rand.NextBool(4)
                    ? DustID.Enchanted_Gold
                    : DustID.DungeonSpirit;
                Dust dust = Dust.NewDustPerfect(
                    pos,
                    dustType,
                    new Vector2(Main.rand.NextFloat(-0.25f, 0.25f), Main.rand.NextFloat(-0.75f, -0.2f)),
                    115,
                    default,
                    Main.rand.NextFloat(0.65f, 0.98f));
                dust.noGravity = true;
            }
        }
    }

    private void SpawnEncoreBurstDust()
    {
        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            float angle = MathHelper.TwoPi * i / count;
            Vector2 dir = angle.ToRotationVector2();
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Dust dust = Dust.NewDustPerfect(
                NPC.Center + dir * 16f,
                dustType,
                dir * Main.rand.NextFloat(3.4f, 5.8f),
                75,
                default,
                Main.rand.NextFloat(1.0f, 1.38f));
            dust.noGravity = true;
        }
    }

    private void SpawnRetreatTransitionVisuals(bool emerging, byte retreatKind)
    {
        bool isQuilt = retreatKind == 2;
        Vector2 footCenter = NPC.Bottom + new Vector2(0f, -6f);

        if (!emerging)
        {
            const int enterCount = 16;
            for (int i = 0; i < enterCount; i++)
            {
                float angle = MathHelper.TwoPi * i / enterCount + Main.rand.NextFloat(-0.15f, 0.15f);
                Vector2 dir = angle.ToRotationVector2();
                int dustType;
                if (isQuilt)
                {
                    dustType = (i % 3) switch
                    {
                        0 => DustID.ShimmerSpark,
                        1 => DustID.Cloud,
                        _ => DustID.PurpleCrystalShard
                    };
                }
                else
                {
                    dustType = (i % 3) switch
                    {
                        0 => DustID.DungeonSpirit,
                        1 => DustID.Enchanted_Gold,
                        _ => DustID.Confetti_Blue
                    };
                }

                Vector2 vel = new Vector2(dir.X * Main.rand.NextFloat(1.4f, 2.8f), dir.Y * 0.65f - Main.rand.NextFloat(0.6f, 1.8f));
                Dust dust = Dust.NewDustPerfect(
                    footCenter + dir * Main.rand.NextFloat(4f, 14f),
                    dustType,
                    vel,
                    isQuilt ? 80 : 90,
                    default,
                    Main.rand.NextFloat(0.85f, 1.25f));
                dust.noGravity = isQuilt || dustType != DustID.Confetti_Blue;
            }

            SoundStyle enterSound = isQuilt
                ? SoundID.Item25 with { Volume = 0.54f, Pitch = 0.60f }
                : SoundID.Item25 with { Volume = 0.58f, Pitch = 0.42f };
            SoundEngine.PlaySound(enterSound, NPC.Center);
            return;
        }

        const int exitCount = 22;
        for (int i = 0; i < exitCount; i++)
        {
            float angle = MathHelper.TwoPi * i / exitCount + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 dir = angle.ToRotationVector2();
            int dustType;
            if (isQuilt)
            {
                dustType = (i % 3) switch
                {
                    0 => DustID.ShimmerSpark,
                    1 => DustID.Cloud,
                    _ => DustID.Enchanted_Pink
                };
            }
            else
            {
                dustType = (i % 4) switch
                {
                    0 => DustID.DungeonSpirit,
                    1 => DustID.Enchanted_Gold,
                    2 => DustID.Confetti_Blue,
                    _ => DustID.Confetti_Yellow
                };
            }

            Vector2 vel = dir * Main.rand.NextFloat(2.2f, 4.4f) + new Vector2(0f, -1.5f);
            Dust dust = Dust.NewDustPerfect(
                NPC.Center + Main.rand.NextVector2Circular(10f, 10f),
                dustType,
                vel,
                80,
                default,
                Main.rand.NextFloat(0.9f, 1.3f));
            dust.noGravity = isQuilt || (dustType != DustID.Confetti_Blue && dustType != DustID.Confetti_Yellow);
        }

        SoundStyle exitSound = isQuilt
            ? SoundID.Item25 with { Volume = 0.60f, Pitch = 0.45f }
            : SoundID.Item25 with { Volume = 0.64f, Pitch = 0.28f };
        SoundEngine.PlaySound(exitSound, NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return true;
        }

        if (IsRetreating)
        {
            DrawRetreatCover(spriteBatch, screenPos, drawColor);
            return false;
        }

        if (!NPC.IsShimmerVariant && domainAlpha > 0.02f)
        {
            DrawStarlightDomain(spriteBatch, screenPos);
        }

        if (transferBeamTimer > 0)
        {
            DrawTransferBeam(spriteBatch, screenPos);
        }

        return true;
    }

    private void DrawRetreatCover(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        bool isQuilt = retreatState == 2;
        Asset<Texture2D> coverAsset = isQuilt ? quiltTexture : suitcaseTexture;
        if (!ModVfxAssets.TryGet(coverAsset, out Texture2D texture))
        {
            return;
        }

        Vector2 bottomCenter = new Vector2(NPC.Center.X, NPC.Bottom.Y + NPC.gfxOffY) - screenPos;
        Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height);
        Vector2 mouthPos = bottomCenter + new Vector2(0f, -texture.Height * 0.62f);

        Color primaryColor = isQuilt ? new Color(196, 148, 255, 0) : new Color(56, 206, 196, 0);
        Color accentColor = isQuilt ? new Color(148, 224, 255, 0) : new Color(246, 212, 126, 0);

        float scaleX = 1f;
        float scaleY = 1f;
        float rotation = 0f;

        bool playingEnter = retreatEnterAnimTimer > 0;
        float p = playingEnter ? 1f - retreatEnterAnimTimer / 26f : 1f;

        if (playingEnter)
        {
            if (p < 0.55f)
            {
                float enterFrac = MathHelper.Clamp(p / 0.55f, 0f, 1f);
                float popScale = MathHelper.Lerp(0.15f, 1f, EaseOutBack(enterFrac));
                scaleX = popScale;
                scaleY = popScale;
            }
            else
            {
                float settleFrac = MathHelper.Clamp((p - 0.55f) / 0.45f, 0f, 1f);
                if (settleFrac < 0.35f)
                {
                    float t = settleFrac / 0.35f;
                    float squash = MathF.Sin(t * MathHelper.PiOver2);
                    scaleX = MathHelper.Lerp(1f, 1.22f, squash);
                    scaleY = MathHelper.Lerp(1f, 0.78f, squash);
                }
                else
                {
                    float t = (settleFrac - 0.35f) / 0.65f;
                    float rebound = MathF.Cos(t * MathHelper.Pi * 1.5f) * (1f - t);
                    scaleX = 1f + 0.22f * rebound;
                    scaleY = 1f - 0.22f * rebound;
                }
            }
        }

        if (pokeShakeTimer > 0)
        {
            float progress = pokeShakeTimer / 22f;
            float wobble = MathF.Sin(progress * MathF.PI * 4f) * progress;
            scaleX *= 1f + wobble * 0.14f;
            scaleY *= 1f - wobble * 0.12f;
            rotation += wobble * 0.11f;
        }

        spriteBatch.Draw(
            texture,
            bottomCenter,
            null,
            NPC.GetAlpha(drawColor),
            rotation,
            origin,
            new Vector2(scaleX, scaleY) * NPC.scale,
            SpriteEffects.None,
            0f);

        if (!playingEnter)
        {
            return;
        }

        if (p < 0.55f)
        {
            float enterFrac = MathHelper.Clamp(p / 0.55f, 0f, 1f);

            if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
            {
                float bloomScale = MathHelper.Lerp(0.46f, 0.12f, enterFrac);
                float bloomAlpha = (0.36f + 0.24f * MathF.Sin(enterFrac * MathHelper.Pi)) * (1f - enterFrac * 0.25f);
                spriteBatch.Draw(
                    bloomTex,
                    mouthPos,
                    null,
                    primaryColor * bloomAlpha,
                    0f,
                    bloomTex.Size() * 0.5f,
                    bloomScale,
                    SpriteEffects.None,
                    0f);
            }

            if (ModVfxAssets.TryGet(ModVfxAssets.MagicVortex, out Texture2D vortexTex))
            {
                Vector2 vortexOrigin = vortexTex.Size() * 0.5f;
                float vortexAlpha = (0.45f + 0.45f * MathF.Sin(enterFrac * MathHelper.Pi)) * (1f - enterFrac * 0.2f);
                float outerRot = enterFrac * MathHelper.TwoPi * 2.2f;
                float innerRot = -enterFrac * MathHelper.TwoPi * 2.8f + 0.6f;
                float outerScale = MathHelper.Lerp(0.54f, 0.09f, enterFrac);
                float innerScale = MathHelper.Lerp(0.38f, 0.06f, enterFrac);

                spriteBatch.Draw(
                    vortexTex,
                    mouthPos,
                    null,
                    primaryColor * vortexAlpha,
                    outerRot,
                    vortexOrigin,
                    outerScale,
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    vortexTex,
                    mouthPos,
                    null,
                    accentColor * (vortexAlpha * 0.85f),
                    innerRot,
                    vortexOrigin,
                    innerScale,
                    SpriteEffects.FlipHorizontally,
                    0f);
            }

            // Shrinking & spinning starlight afterimage of Fer diving into the container
            Asset<Texture2D> npcAsset = npcProfile?.GetTextureNPCShouldUse(NPC);
            if (!ModVfxAssets.TryGet(npcAsset, out Texture2D npcTex))
            {
                ModVfxAssets.TryGet(TextureAssets.Npc[Type], out npcTex);
            }

            if (npcTex is not null)
            {
                Rectangle srcRect = NPC.frame.Width > 0 && NPC.frame.Height > 0
                    ? NPC.frame
                    : new Rectangle(0, 0, npcTex.Width, npcTex.Height / Math.Max(1, Main.npcFrameCount[Type]));
                Vector2 npcOrigin = srcRect.Size() * 0.5f;
                SpriteEffects npcEffects = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                Vector2 startPos = mouthPos + new Vector2(0f, -34f);
                Vector2 ghostPos = Vector2.Lerp(startPos, mouthPos, enterFrac * enterFrac);
                float ghostScale = MathHelper.Lerp(1.0f, 0.15f, enterFrac) * NPC.scale;
                float spinDir = NPC.spriteDirection == 1 ? 1f : -1f;
                float ghostRot = spinDir * enterFrac * enterFrac * MathHelper.TwoPi * 1.45f;
                float ghostAlpha = 0.82f * (1f - enterFrac * 0.55f);

                Color tintBase = Color.Lerp(Color.White, new Color(primaryColor.R, primaryColor.G, primaryColor.B, 255), 0.38f) * ghostAlpha;
                spriteBatch.Draw(npcTex, ghostPos, srcRect, tintBase, ghostRot, npcOrigin, ghostScale, npcEffects, 0f);

                Color additiveSheen = primaryColor * (0.58f * (1f - enterFrac * 0.3f));
                spriteBatch.Draw(npcTex, ghostPos, srcRect, additiveSheen, ghostRot, npcOrigin, ghostScale * 1.06f, npcEffects, 0f);
            }
        }
        else
        {
            float settleFrac = MathHelper.Clamp((p - 0.55f) / 0.45f, 0f, 1f);
            float burstEase = 1f - MathF.Pow(1f - settleFrac, 3f);
            float burstFade = 1f - settleFrac;

            if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
            {
                Vector2 shockOrigin = shockTex.Size() * 0.5f;
                float shockScale = MathHelper.Lerp(0.10f, 0.58f, burstEase);
                spriteBatch.Draw(
                    shockTex,
                    mouthPos,
                    null,
                    primaryColor * (0.82f * burstFade),
                    0f,
                    shockOrigin,
                    shockScale,
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    shockTex,
                    mouthPos,
                    null,
                    accentColor * (0.58f * burstFade),
                    0f,
                    shockOrigin,
                    shockScale * 0.82f,
                    SpriteEffects.None,
                    0f);
            }

            if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
            {
                Vector2 starOrigin = star8Tex.Size() * 0.5f;
                float starScale = MathHelper.Lerp(0.42f, 0.14f, settleFrac);
                float starRot = settleFrac * 0.85f;
                spriteBatch.Draw(
                    star8Tex,
                    mouthPos,
                    null,
                    accentColor * (0.88f * burstFade),
                    starRot,
                    starOrigin,
                    starScale,
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    star8Tex,
                    mouthPos,
                    null,
                    new Color(246, 250, 255, 0) * (0.92f * burstFade),
                    -starRot * 0.5f,
                    starOrigin,
                    starScale * 0.65f,
                    SpriteEffects.None,
                    0f);
            }
        }
    }

    private void DrawRetreatExitEffect(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        Vector2 center = NPC.Center - screenPos;
        bool isQuilt = lastRetreatKind == 2;
        Color primaryColor = isQuilt ? new Color(196, 148, 255, 0) : new Color(56, 206, 196, 0);
        Color accentColor = isQuilt ? new Color(148, 224, 255, 0) : new Color(246, 212, 126, 0);

        float q = 1f - retreatExitAnimTimer / 18f;
        float ease = 1f - MathF.Pow(1f - q, 3f);
        float fade = 1f - q;

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            spriteBatch.Draw(
                bloomTex,
                center,
                null,
                primaryColor * (0.45f * fade),
                0f,
                bloomTex.Size() * 0.5f,
                MathHelper.Lerp(0.55f, 0.22f, ease),
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float ringScale = MathHelper.Lerp(0.14f, 0.72f, ease);
            spriteBatch.Draw(
                shockTex,
                center,
                null,
                primaryColor * (0.82f * fade),
                0f,
                shockOrigin,
                ringScale,
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                shockTex,
                center,
                null,
                accentColor * (0.65f * fade),
                0f,
                shockOrigin,
                ringScale * 0.80f,
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.MagicVortex, out Texture2D vortexTex))
        {
            Vector2 vortexOrigin = vortexTex.Size() * 0.5f;
            float vortexScale = MathHelper.Lerp(0.24f, 0.56f, ease);
            spriteBatch.Draw(
                vortexTex,
                center,
                null,
                primaryColor * (0.68f * fade),
                q * MathHelper.TwoPi * 1.4f,
                vortexOrigin,
                vortexScale,
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
        {
            Vector2 starOrigin = star8Tex.Size() * 0.5f;
            float starScale = MathHelper.Lerp(0.48f, 0.16f, q);
            float rot = q * 0.9f;
            spriteBatch.Draw(
                star8Tex,
                center,
                null,
                accentColor * (0.90f * fade),
                rot,
                starOrigin,
                starScale,
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                star8Tex,
                center,
                null,
                new Color(246, 250, 255, 0) * (0.95f * fade),
                -rot * 0.6f,
                starOrigin,
                starScale * 0.62f,
                SpriteEffects.None,
                0f);
        }
    }

    private void DrawStarlightDomain(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        Vector2 center = NPC.Center - screenPos;
        float r = visualDomainRadius;
        float time = (float)Main.GameUpdateCount;
        bool encore = encoreTimer > 0;
        float encoreBlend = Math.Clamp(_encoreVisualBlend, 0f, 1f);
        float alpha = domainAlpha;

        Color outerCyanSilk = new Color(70, 200, 245, 0);
        Color innerGoldSilk = new Color(255, 232, 140, 0);
        Color outerTeal = new Color(62, 218, 206, 0);
        Color goldColor = new Color(248, 214, 126, 0);
        Color starWhiteColor = new Color(244, 248, 255, 0);

        // Layer 1: Zero-haze silky gold-cyan stardust boundary ring with soft underground fade
        int segs = encore ? 132 : 96;
        float stepAng = MathHelper.TwoPi / segs;

        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beamTex))
        {
            Rectangle beamSlice = new(32, 0, Math.Max(1, beamTex.Width - 64), beamTex.Height);
            Vector2 beamOrigin = new(0f, beamSlice.Height * 0.5f);
            float outerScaleY = MathHelper.Lerp(0.22f, 0.28f, encoreBlend);
            float innerScaleY = MathHelper.Lerp(0.10f, 0.13f, encoreBlend);
            float outerAlphaBase = MathHelper.Lerp(0.24f, 0.36f, encoreBlend) * alpha;
            float innerAlphaBase = MathHelper.Lerp(0.36f, 0.56f, encoreBlend) * alpha;

            for (int i = 0; i < segs; i++)
            {
                float ang0 = i * stepAng;
                float ang1 = (i + 1) * stepAng;
                float wobble0 = 1f + 0.014f * MathF.Sin(ang0 * 5f + time * 0.025f);
                float wobble1 = 1f + 0.014f * MathF.Sin(ang1 * 5f + time * 0.025f);

                Vector2 p0 = center + ang0.ToRotationVector2() * (r * wobble0);
                Vector2 p1 = center + ang1.ToRotationVector2() * (r * wobble1);
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.1f)
                {
                    continue;
                }

                float segRot = diff.ToRotation();
                float midAng = ang0 + stepAng * 0.5f;
                float midWobble = 0.5f * (wobble0 + wobble1);
                float segWorldY = NPC.Center.Y + MathF.Sin(midAng) * r * midWobble;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - segWorldY) / 76f, 0.10f, 1f);
                float shimmer = 0.55f + 0.45f * MathF.Sin(midAng * 7f - time * 0.04f);

                float scaleX = (segLen + 0.6f) / beamSlice.Width;
                float fadeFactor = shimmer * groundFade;

                spriteBatch.Draw(
                    beamTex,
                    p0,
                    beamSlice,
                    outerCyanSilk * (outerAlphaBase * fadeFactor),
                    segRot,
                    beamOrigin,
                    new Vector2(scaleX, outerScaleY),
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    beamTex,
                    p0,
                    beamSlice,
                    innerGoldSilk * (innerAlphaBase * fadeFactor),
                    segRot,
                    beamOrigin,
                    new Vector2(scaleX, innerScaleY),
                    SpriteEffects.None,
                    0f);
            }
        }
        else if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;
            float outerScaleY = MathHelper.Lerp(8f, 11f, encoreBlend) / bloomTex.Height;
            float innerScaleY = MathHelper.Lerp(3.5f, 4.8f, encoreBlend) / bloomTex.Height;
            float outerAlphaBase = MathHelper.Lerp(0.24f, 0.36f, encoreBlend) * alpha;
            float innerAlphaBase = MathHelper.Lerp(0.36f, 0.56f, encoreBlend) * alpha;

            for (int i = 0; i < segs; i++)
            {
                float ang0 = i * stepAng;
                float ang1 = (i + 1) * stepAng;
                float wobble0 = 1f + 0.014f * MathF.Sin(ang0 * 5f + time * 0.025f);
                float wobble1 = 1f + 0.014f * MathF.Sin(ang1 * 5f + time * 0.025f);

                Vector2 p0 = center + ang0.ToRotationVector2() * (r * wobble0);
                Vector2 p1 = center + ang1.ToRotationVector2() * (r * wobble1);
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.1f)
                {
                    continue;
                }

                Vector2 midPos = (p0 + p1) * 0.5f;
                float segRot = diff.ToRotation();
                float midAng = ang0 + stepAng * 0.5f;
                float midWobble = 0.5f * (wobble0 + wobble1);
                float segWorldY = NPC.Center.Y + MathF.Sin(midAng) * r * midWobble;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - segWorldY) / 76f, 0.10f, 1f);
                float shimmer = 0.55f + 0.45f * MathF.Sin(midAng * 7f - time * 0.04f);

                float scaleX = (segLen * 1.45f) / bloomTex.Width;
                float fadeFactor = shimmer * groundFade;

                spriteBatch.Draw(
                    bloomTex,
                    midPos,
                    null,
                    outerCyanSilk * (outerAlphaBase * fadeFactor),
                    segRot,
                    bloomOrigin,
                    new Vector2(scaleX, outerScaleY),
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    bloomTex,
                    midPos,
                    null,
                    innerGoldSilk * (innerAlphaBase * fadeFactor),
                    segRot,
                    bloomOrigin,
                    new Vector2(scaleX, innerScaleY),
                    SpriteEffects.None,
                    0f);
            }
        }

        // Layer 2: Breathing 4-pt starlight motes biased above ground (24 normal / 42 Encore)
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star4Tex))
        {
            Vector2 starOrigin = star4Tex.Size() * 0.5f;
            int starCount = encore ? 42 : 24;
            for (int i = 0; i < starCount; i++)
            {
                float baseAngle = i * 2.399963f;
                float radialFrac = 0.18f + 0.76f * MathF.Sqrt((i + 0.5f) / starCount);
                float orbitSpeed = 0.0004f + ((i * 37) % 13) * 0.00006f;
                float angle = baseAngle + time * orbitSpeed;
                Vector2 localOffset = angle.ToRotationVector2() * (r * radialFrac);
                if (localOffset.Y > r * 0.18f)
                {
                    localOffset.Y *= 0.45f;
                }

                Vector2 starPos = center + localOffset;
                float starWorldY = NPC.Center.Y + localOffset.Y;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - starWorldY) / 76f, 0.10f, 1f);

                float twinkleSpeed = 0.018f + ((i * 53) % 11) * 0.0025f;
                float phase = i * 1.6180339f;
                float twinkle = 0.5f + 0.5f * MathF.Sin(time * twinkleSpeed * 2.2f + phase);
                float starScale = MathHelper.Lerp(0.06f, 0.22f, twinkle * twinkle);
                float starAlpha = (0.24f + 0.66f * twinkle) * groundFade * alpha;

                Color starColor = (i % 3) switch
                {
                    0 => outerTeal,
                    1 => starWhiteColor,
                    _ => goldColor
                };

                spriteBatch.Draw(
                    star4Tex,
                    starPos,
                    null,
                    starColor * starAlpha,
                    (i % 2 == 0 ? 1f : -1f) * time * 0.0025f + phase,
                    starOrigin,
                    starScale,
                    SpriteEffects.None,
                    0f);
            }
        }

        // Layer 3: Smooth meteor streaks gliding inside domain (2 normal / 4 Encore)
        if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D meteorTex))
        {
            Vector2 meteorOrigin = meteorTex.Size() * 0.5f;
            int meteorCount = encore ? 4 : 2;
            float maxMeteorRadiusSq = r * r * 0.90f * 0.90f;
            const uint activeTicks = 28u;
            for (int m = 0; m < meteorCount; m++)
            {
                uint period = (uint)(96 + m * 11);
                uint rawTick = Main.GameUpdateCount + (uint)(m * 43);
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

                float velAngle = MathHelper.Pi * (0.18f + 0.64f * h1);
                if (h3 > 0.5f)
                {
                    velAngle += MathHelper.Pi;
                }

                Vector2 dir = velAngle.ToRotationVector2();
                Vector2 perp = new Vector2(-dir.Y, dir.X);

                float chordOffset = MathHelper.Lerp(-0.66f * r, 0.66f * r, h2);
                float halfChord = MathF.Sqrt(Math.Max(0f, r * r * 0.84f * 0.84f - chordOffset * chordOffset));
                if (halfChord < 40f)
                {
                    continue;
                }

                float headDist = MathHelper.Lerp(-halfChord, halfChord, progress);
                Vector2 localPos = perp * chordOffset + dir * headDist;
                if (localPos.LengthSquared() > maxMeteorRadiusSq)
                {
                    continue;
                }

                Vector2 drawPos = center + localPos;
                float meteorWorldY = NPC.Center.Y + localPos.Y;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - meteorWorldY) / 76f, 0.12f, 1f);

                float envelope = MathF.Sin(progress * MathHelper.Pi);
                Color meteorColor = (m % 2 == 0 || !encore) ? outerTeal : goldColor;
                Vector2 meteorScale = new Vector2(0.36f, 0.24f) * (0.75f + 0.25f * envelope);

                spriteBatch.Draw(
                    meteorTex,
                    drawPos,
                    null,
                    meteorColor * (0.85f * envelope * groundFade * alpha),
                    velAngle,
                    meteorOrigin,
                    meteorScale,
                    SpriteEffects.None,
                    0f);
            }
        }

        // Layer 4: Encore activation shockwave rings
        if (encoreWaveProgress < 1f && ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float p = encoreWaveProgress;
            float ease = 1f - MathF.Pow(1f - p, 3f);
            float maxScale = (EncoreDomainRadius * 2f) / 256f;
            float waveScale = MathHelper.Lerp(0.2f, maxScale, ease);
            float fade = (1f - p) * (1f - p * 0.3f);

            spriteBatch.Draw(
                shockTex,
                center,
                null,
                outerTeal * (0.75f * fade),
                0f,
                shockOrigin,
                waveScale,
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                shockTex,
                center,
                null,
                goldColor * (0.65f * fade),
                0f,
                shockOrigin,
                waveScale * 0.94f,
                SpriteEffects.None,
                0f);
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

    private void DrawTransferBeam(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        Vector2 start = NPC.Center - screenPos;
        Vector2 end = transferBeamTarget - screenPos;
        Vector2 diff = end - start;
        float length = diff.Length();
        if (length < 4f)
        {
            return;
        }

        float alpha = transferBeamTimer / 18f;
        float rotation = diff.ToRotation();
        Color tealColor = new Color(54, 198, 188, 0);
        Color goldColor = new Color(248, 214, 126, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beamTex))
        {
            Vector2 beamOrigin = new Vector2(0f, beamTex.Height * 0.5f);
            float lengthScale = length / beamTex.Width;

            spriteBatch.Draw(
                beamTex,
                start,
                null,
                tealColor * (0.72f * alpha),
                rotation,
                beamOrigin,
                new Vector2(lengthScale, 0.42f * (0.6f + 0.4f * alpha)),
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                beamTex,
                start,
                null,
                goldColor * (0.88f * alpha),
                rotation,
                beamOrigin,
                new Vector2(lengthScale, 0.20f * alpha),
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;
            float bloomScale = 0.16f + 0.06f * alpha;
            spriteBatch.Draw(bloomTex, start, null, tealColor * (0.50f * alpha), 0f, bloomOrigin, bloomScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(bloomTex, end, null, goldColor * (0.55f * alpha), 0f, bloomOrigin, bloomScale, SpriteEffects.None, 0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D starTex))
        {
            Vector2 starOrigin = starTex.Size() * 0.5f;
            float starScale = 0.14f + 0.08f * alpha;
            float starRot = (1f - alpha) * 0.8f;
            spriteBatch.Draw(starTex, start, null, tealColor * (0.85f * alpha), starRot, starOrigin, starScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(starTex, end, null, goldColor * (0.90f * alpha), -starRot, starOrigin, starScale, SpriteEffects.None, 0f);
        }
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        if (!IsRetreating && retreatExitAnimTimer > 0)
        {
            DrawRetreatExitEffect(spriteBatch, screenPos);
        }

        if (NPC.IsShimmerVariant || IsRetreating)
        {
            return;
        }

        if (barnabyTexture is null || !barnabyTexture.IsLoaded)
        {
            return;
        }

        Texture2D texture = barnabyTexture.Value;
        // Terraria TownNPC base sprite faces left: spriteDirection == 1 means flipped to face right.
        bool facingRight = NPC.spriteDirection == 1;
        SpriteEffects effects = facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        float targetOffsetX = facingRight ? -20f : 20f;
        if (!barnabyOffsetInitialized)
        {
            barnabyOffsetX = targetOffsetX;
            barnabyOffsetInitialized = true;
        }
        else
        {
            barnabyOffsetX = MathHelper.Lerp(barnabyOffsetX, targetOffsetX, 0.14f);
        }

        float bobY = MathF.Sin((float)Main.GameUpdateCount * 0.06f + NPC.whoAmI * 1.7f) * 3f;
        Vector2 drawPos = NPC.Center + new Vector2(barnabyOffsetX, -14f + bobY + NPC.gfxOffY) - screenPos;
        Vector2 origin = texture.Size() * 0.5f;

        spriteBatch.Draw(texture, drawPos, null, NPC.GetAlpha(drawColor), 0f, origin, NPC.scale, effects, 0f);
    }
}
