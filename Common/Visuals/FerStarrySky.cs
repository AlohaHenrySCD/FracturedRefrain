using System;
using System.Collections.Generic;
using FracturedRefrain.Content.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

/// <summary>
/// Client-only background CustomSky rendering a 2K (2560x1120) Van Gogh Starry Night oil painting dome
/// with hardware LinearClamp smoothing, seamless star-wind flow, and subtle twinkling starlight
/// behind background mountains, trees, and tiles when Fer's Starlight Domain is active.
/// </summary>
public sealed class FerStarrySky : CustomSky
{
    public const string SkyKey = "FracturedRefrain:FerStarrySky";

    internal static float TargetEncoreStrength;

    private bool _isActive;
    private float _intensity;
    private float _encoreStrength;
    private float _scrollBase;
    private float _scrollWind;

    internal bool IsEnabled => _isActive;

    public override void Activate(Vector2 position, params object[] args)
    {
        _isActive = true;
    }

    public override void Deactivate(params object[] args)
    {
        _isActive = false;
    }

    public override void Reset()
    {
        _isActive = false;
        _intensity = 0f;
        _encoreStrength = 0f;
        _scrollBase = 0f;
        _scrollWind = 0f;
    }

    public override bool IsActive() => _isActive || _intensity > 0.001f;

    public override void Update(GameTime gameTime)
    {
        float delta = _isActive ? 0.03f : -0.025f;
        _intensity = Math.Clamp(_intensity + delta, 0f, 1f);
        _encoreStrength = MathHelper.Lerp(_encoreStrength, TargetEncoreStrength, 0.05f);

        _scrollBase += MathHelper.Lerp(0.22f, 0.38f, _encoreStrength);
        _scrollWind += MathHelper.Lerp(0.55f, 0.95f, _encoreStrength);
    }

    public override float GetCloudAlpha()
    {
        return 1f - _intensity * MathHelper.Lerp(0.35f, 0.78f, _encoreStrength);
    }

    public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
    {
        // Only draw at the deepest sky layer behind distant mountains, trees, and world tiles.
        if (maxDepth < 3.4028235E+38f || minDepth >= 3.4028235E+38f || _intensity <= 0.001f)
        {
            return;
        }

        float sw = Main.screenWidth;
        float sh = Main.screenHeight;
        float time = (float)Main.GameUpdateCount;

        spriteBatch.End();
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.BackgroundViewMatrix.TransformationMatrix);
        try
        {
            // Layer 1: 2K (2560x1120) Van Gogh Starry Night master canvas with gentle widescreen pan
            if (ModVfxAssets.TryGet(ModVfxAssets.SkyVanGoghBase, out Texture2D baseTex))
            {
                float baseScale = MathF.Max(sw / baseTex.Width, (sh * 0.88f) / baseTex.Height) * 1.06f;
                float drawW = baseTex.Width * baseScale;
                float slackX = MathF.Max(0f, drawW - sw);
                float panX = -slackX * (0.5f + 0.42f * MathF.Sin(_scrollBase * 0.0045f));
                float panY = -4f + 4f * MathF.Cos(_scrollBase * 0.0032f);
                float baseAlpha = MathHelper.Lerp(0.56f, 0.94f, _encoreStrength) * _intensity;

                spriteBatch.Draw(
                    baseTex,
                    new Vector2(panX, panY),
                    null,
                    Color.White * baseAlpha,
                    0f,
                    Vector2.Zero,
                    baseScale,
                    SpriteEffects.None,
                    0f);
            }

            // Layer 2: 2K seamless horizontally tiling golden-cyan star-wind streams (premultiplied additive)
            if (ModVfxAssets.TryGet(ModVfxAssets.SkyVanGoghWind, out Texture2D windTex))
            {
                float windScale = MathF.Max(sw / windTex.Width, (sh * 0.88f) / windTex.Height);
                float tileW = windTex.Width * windScale;
                float off = ((_scrollWind % tileW) + tileW) % tileW;
                float windAlpha = MathHelper.Lerp(0.42f, 0.82f, _encoreStrength) * _intensity;
                Color windColor = new Color(255, 255, 255, 0) * windAlpha;

                for (float x = -off; x < sw; x += tileW)
                {
                    spriteBatch.Draw(
                        windTex,
                        new Vector2(x, 0f),
                        null,
                        windColor,
                        0f,
                        Vector2.Zero,
                        windScale,
                        SpriteEffects.None,
                        0f);
                }
            }

            // Layer 3: 26 subtle twinkling 4-point starlight motes across the upper dome
            if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flareTex))
            {
                const int twinkleCount = 26;
                Vector2 flareOrigin = flareTex.Size() * 0.5f;

                for (int i = 0; i < twinkleCount; i++)
                {
                    float xFrac = 0.04f + 0.92f * ((i * 0.75487767f + 0.21f) % 1f);
                    float yFrac = 0.06f + 0.46f * ((i * 0.56984029f + 0.17f) % 1f);
                    float phase = i * 1.618034f;
                    float pulse = 0.5f + 0.5f * MathF.Sin(time * (0.028f + (i % 5) * 0.0045f) + phase);
                    float starScale = MathHelper.Clamp(
                        MathHelper.Lerp(0.07f, 0.19f, (i % 7) / 6f) * (0.82f + 0.22f * pulse),
                        0.07f,
                        0.20f);

                    Color baseTint = (i % 3) switch
                    {
                        0 => new Color(255, 224, 140, 0),
                        1 => new Color(148, 228, 255, 0),
                        _ => new Color(245, 248, 255, 0)
                    };

                    float twinkleAlpha = (0.28f + 0.72f * pulse * pulse) * MathHelper.Lerp(0.55f, 0.95f, _encoreStrength) * _intensity;
                    float rot = (i % 2 == 0 ? 1f : -1f) * time * 0.002f + phase;

                    spriteBatch.Draw(
                        flareTex,
                        new Vector2(sw * xFrac, sh * yFrac),
                        null,
                        baseTint * twinkleAlpha,
                        rot,
                        flareOrigin,
                        starScale,
                        SpriteEffects.None,
                        0f);
                }
            }
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.BackgroundViewMatrix.TransformationMatrix);
        }
    }
}

/// <summary>
/// Registers and cleans up <see cref="FerStarrySky"/> on the client.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class FerStarrySkySystem : ModSystem
{
    private static bool _registered;

    public override void Load()
    {
        if (Main.dedServ)
        {
            return;
        }

        SkyManager.Instance[FerStarrySky.SkyKey] = new FerStarrySky();
        _registered = true;
    }

    public override void Unload()
    {
        FerStarrySky.TargetEncoreStrength = 0f;
        if (!Main.dedServ && _registered && SkyManager.Instance is not null)
        {
            try
            {
                CustomSky sky = SkyManager.Instance[FerStarrySky.SkyKey];
                sky?.Deactivate();
                sky?.Reset();
            }
            catch (KeyNotFoundException)
            {
            }
        }

        _registered = false;
    }
}

/// <summary>
/// Gentle-priority SceneEffect activating Fer's Starry Night sky when a local player is near her active domain.
/// </summary>
public sealed class FerStarrySkySceneEffect : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.Environment;

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return false;
        }

        int ferType = ModContent.NPCType<Fer>();
        const float maxRangeSq = 1400f * 1400f;
        float bestDistSq = maxRangeSq;
        Fer nearestFer = null;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type != ferType || npc.ModNPC is not Fer fer || !fer.IsDomainActiveForVisual)
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(player.Center, npc.Center);
            if (distSq <= bestDistSq)
            {
                bestDistSq = distSq;
                nearestFer = fer;
            }
        }

        if (nearestFer is not null)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                FerStarrySky.TargetEncoreStrength = nearestFer.IsEncoreActiveForVisual ? 1f : 0f;
            }

            return true;
        }

        if (player.whoAmI == Main.myPlayer)
        {
            FerStarrySky.TargetEncoreStrength = 0f;
        }

        return false;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer || SkyManager.Instance is null)
        {
            return;
        }

        CustomSky sky;
        try
        {
            sky = SkyManager.Instance[FerStarrySky.SkyKey];
        }
        catch (KeyNotFoundException)
        {
            return;
        }

        if (sky is not FerStarrySky ferSky)
        {
            return;
        }

        if (isActive)
        {
            if (!ferSky.IsEnabled)
            {
                SkyManager.Instance.Activate(FerStarrySky.SkyKey, player.Center);
            }
        }
        else if (ferSky.IsEnabled)
        {
            SkyManager.Instance.Deactivate(FerStarrySky.SkyKey);
        }
    }
}
