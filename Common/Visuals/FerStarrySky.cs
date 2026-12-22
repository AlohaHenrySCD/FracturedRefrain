using System;
using System.Collections.Generic;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

/// <summary>
/// Client-only background CustomSky rendering a Lunar-Pillar-tier Starry Night atmosphere:
/// deep midnight gradient backdrop, 360-degree wrap-X 2K Van Gogh vortex cloud sea,
/// feathered-edge 2K Starry Night dome, 72 multi-depth 3D parallax stars woven between mountain layers,
/// world tile tinting (<see cref="OnTileColor"/>), cloud fading, and a paired FilterMiniTower screen shader.
/// </summary>
public sealed class FerStarrySky : CustomSky
{
    public const string SkyKey = "FracturedRefrain:FerStarrySky";

    private const int StarCount = 72;
    private const float MinStarDepth = 1.4f;
    private const float MaxStarDepth = 9.2f;

    internal static float TargetEncoreStrength;

    private readonly struct ParallaxStar
    {
        public readonly float BaseX;
        public readonly float BaseY;
        public readonly float Depth;
        public readonly float Scale;
        public readonly float Phase;
        public readonly float SpeedX;
        public readonly float SpeedY;
        public readonly byte ColorKind;

        public ParallaxStar(
            float baseX,
            float baseY,
            float depth,
            float scale,
            float phase,
            float speedX,
            float speedY,
            byte colorKind)
        {
            BaseX = baseX;
            BaseY = baseY;
            Depth = depth;
            Scale = scale;
            Phase = phase;
            SpeedX = speedX;
            SpeedY = speedY;
            ColorKind = colorKind;
        }
    }

    private readonly ParallaxStar[] _stars = new ParallaxStar[StarCount];

    private bool _isActive;
    private float _intensity;
    private float _encoreStrength;
    private float _scrollBase;
    private float _scrollWind;

    internal bool IsEnabled => _isActive;

    public FerStarrySky()
    {
        Random rng = new Random(188906);
        for (int i = 0; i < StarCount; i++)
        {
            float depthT = (i + (float)rng.NextDouble() * 0.85f) / StarCount;
            float depth = MathHelper.Lerp(MinStarDepth, MaxStarDepth, Math.Clamp(depthT, 0f, 1f));
            float nearness = 1f - MathHelper.Clamp((depth - MinStarDepth) / (MaxStarDepth - MinStarDepth), 0f, 1f);
            float scale = MathHelper.Lerp(0.065f, 0.21f, nearness) * (0.85f + 0.30f * (float)rng.NextDouble());

            _stars[i] = new ParallaxStar(
                baseX: (float)rng.NextDouble() * 2600f,
                baseY: (float)rng.NextDouble() * 1200f,
                depth: depth,
                scale: scale,
                phase: (float)rng.NextDouble() * MathHelper.TwoPi,
                speedX: MathHelper.Lerp(0.06f, 0.24f, nearness) * (rng.Next(2) == 0 ? 1f : -0.6f),
                speedY: (float)(rng.NextDouble() * 2.0 - 1.0) * 0.05f,
                colorKind: (byte)(i % 3));
        }

        // Keep farthest stars first so depth-bucketed drawing remains deterministic.
        Array.Sort(_stars, static (a, b) => b.Depth.CompareTo(a.Depth));
    }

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

    public override Color OnTileColor(Color inColor)
    {
        if (_intensity <= 0.001f)
        {
            return inColor;
        }

        float tintStrength = _intensity * MathHelper.Lerp(0.30f, 0.56f, _encoreStrength);
        Vector4 target = Vector4.Lerp(new Vector4(0.32f, 0.48f, 0.82f, 1f), new Vector4(0.24f, 0.38f, 0.78f, 1f), _encoreStrength);
        Vector4 blended = Vector4.Lerp(inColor.ToVector4(), inColor.ToVector4() * target * 1.45f + new Vector4(0.04f, 0.07f, 0.16f, 0f), tintStrength);
        return new Color(
            Math.Clamp(blended.X, 0f, 1f),
            Math.Clamp(blended.Y, 0f, 1f),
            Math.Clamp(blended.Z, 0f, 1f),
            inColor.A / 255f);
    }

    public override float GetCloudAlpha()
    {
        return 1f - _intensity * MathHelper.Lerp(0.50f, 0.90f, _encoreStrength);
    }

    public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
    {
        if (_intensity <= 0.001f)
        {
            return;
        }

        float sw = Main.screenWidth;
        float sh = Main.screenHeight;
        float time = (float)Main.GameUpdateCount;

        // A. Deepest sky layer: midnight backdrop + infinite wrap-X vortex sea + centered feathered 2K dome.
        // Main.DrawBG already begins spriteBatch with BlendState.AlphaBlend, SamplerState.LinearClamp,
        // and the zoom-compensated background matrix; keep it intact so subsequent CustomSky masks
        // (Moon Lord, Undying Wyrms, etc.) and background layers do not shift by ZoomMatrix.Translation.
        if (maxDepth >= 3.4028235E+38f && minDepth < 3.4028235E+38f)
        {
            DrawMidnightBackdrop(spriteBatch, sw, sh);
            DrawVortexCloudSea(spriteBatch, sw, sh);
            DrawFeatheredDome(spriteBatch, sw, sh);
        }

        // B. Multi-depth 3D parallax stars woven across background mountain layers without switching SpriteBatch.
        DrawParallaxStars(spriteBatch, minDepth, maxDepth, sw, sh, time);
    }

    private void DrawMidnightBackdrop(SpriteBatch spriteBatch, float sw, float sh)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null)
        {
            return;
        }

        const int bands = 8;
        const float pad = 40f;
        float totalY = -pad;
        float totalH = sh + pad * 2f;
        int rectX = -(int)pad;
        int rectW = (int)MathF.Ceiling(sw + pad * 2f);
        float alpha = MathHelper.Lerp(0.58f, 0.90f, _encoreStrength) * _intensity;

        Color topColor = new(6, 12, 34);
        Color midColor = new(12, 24, 58);
        Color botColor = new(18, 34, 72);

        for (int i = 0; i < bands; i++)
        {
            float t = (i + 0.5f) / bands;
            Color bandColor = t < 0.5f
                ? Color.Lerp(topColor, midColor, t * 2f)
                : Color.Lerp(midColor, botColor, (t - 0.5f) * 2f);

            int y0 = (int)MathF.Floor(totalY + totalH * i / bands);
            int y1 = (int)MathF.Ceiling(totalY + totalH * (i + 1) / bands);
            spriteBatch.Draw(pixel, new Rectangle(rectX, y0, rectW, Math.Max(1, y1 - y0)), bandColor * alpha);
        }
    }

    private void DrawVortexCloudSea(SpriteBatch spriteBatch, float sw, float sh)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.SkyVanGoghWind, out Texture2D seaTex))
        {
            return;
        }

        float seaScale = MathF.Max(sw / seaTex.Width, (sh * 0.92f) / seaTex.Height);
        float tileW = seaTex.Width * seaScale;
        float off = ((_scrollWind % tileW) + tileW) % tileW;
        float seaAlpha = MathHelper.Lerp(0.55f, 0.92f, _encoreStrength) * _intensity;
        Color seaColor = new Color(255, 255, 255, 0) * seaAlpha;

        for (float x = -off - tileW; x < sw + tileW; x += tileW)
        {
            spriteBatch.Draw(
                seaTex,
                new Vector2(x, 0f),
                null,
                seaColor,
                0f,
                Vector2.Zero,
                seaScale,
                SpriteEffects.None,
                0f);
        }
    }

    private void DrawFeatheredDome(SpriteBatch spriteBatch, float sw, float sh)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.SkyVanGoghBase, out Texture2D domeTex))
        {
            return;
        }

        float domeScale = MathF.Max(sw / domeTex.Width, (sh * 0.86f) / domeTex.Height) * 1.04f;
        Vector2 domeCenter = new(
            sw * 0.5f + MathF.Sin(_scrollBase * 0.004f) * 28f,
            domeTex.Height * domeScale * 0.48f + MathF.Cos(_scrollBase * 0.003f) * 5f);
        float domeAlpha = MathHelper.Lerp(0.68f, 0.96f, _encoreStrength) * _intensity;

        spriteBatch.Draw(
            domeTex,
            domeCenter,
            null,
            Color.White * domeAlpha,
            0f,
            domeTex.Size() * 0.5f,
            domeScale,
            SpriteEffects.None,
            0f);
    }

    private void DrawParallaxStars(
        SpriteBatch spriteBatch,
        float minDepth,
        float maxDepth,
        float sw,
        float sh,
        float time)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flareTex))
        {
            return;
        }

        bool hasBloom = ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex);
        Vector2 flareOrigin = flareTex.Size() * 0.5f;
        Vector2 bloomOrigin = hasBloom ? bloomTex.Size() * 0.5f : Vector2.Zero;

        float wrapW = sw + 128f;
        float wrapH = sh * 0.85f + 64f;
        float encoreBoost = MathHelper.Lerp(0.62f, 1.0f, _encoreStrength) * _intensity;

        for (int i = 0; i < _stars.Length; i++)
        {
            ref readonly ParallaxStar star = ref _stars[i];
            if (star.Depth < minDepth || star.Depth >= maxDepth)
            {
                continue;
            }

            float rawX = star.BaseX - Main.screenPosition.X / star.Depth + time * star.SpeedX;
            float rawY = star.BaseY - Main.screenPosition.Y / (star.Depth * 1.4f) + time * star.SpeedY;
            float drawX = ((rawX % wrapW) + wrapW) % wrapW - 64f;
            float drawY = ((rawY % wrapH) + wrapH) % wrapH - 64f;
            Vector2 pos = new(drawX, drawY);

            float depthNorm = MathHelper.Clamp((star.Depth - MinStarDepth) / (MaxStarDepth - MinStarDepth), 0f, 1f);
            float pulse = 0.5f + 0.5f * MathF.Sin(time * (0.025f + star.ColorKind * 0.006f) + star.Phase);
            float alpha = MathHelper.Lerp(0.95f, 0.36f, depthNorm) * (0.35f + 0.65f * pulse * pulse) * encoreBoost;

            Color starTint = star.ColorKind switch
            {
                0 => new Color(255, 224, 140, 0),
                1 => new Color(132, 214, 255, 0),
                _ => new Color(245, 248, 255, 0)
            };

            float starScale = star.Scale * (0.86f + 0.24f * pulse);
            float rot = (star.ColorKind == 1 ? -1f : 1f) * time * 0.0022f + star.Phase;

            if (hasBloom && star.Depth < 3.4f)
            {
                float bloomScale = starScale * (float)flareTex.Width / bloomTex.Width * 1.25f;
                spriteBatch.Draw(
                    bloomTex,
                    pos,
                    null,
                    starTint * (alpha * 0.28f),
                    0f,
                    bloomOrigin,
                    bloomScale,
                    SpriteEffects.None,
                    0f);
            }

            spriteBatch.Draw(
                flareTex,
                pos,
                null,
                starTint * alpha,
                rot,
                flareOrigin,
                starScale,
                SpriteEffects.None,
                0f);
        }
    }
}

/// <summary>
/// Registers and cleans up <see cref="FerStarrySky"/> and its FilterMiniTower screen shader on the client.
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

        if (Filters.Scene is not null)
        {
            Filters.Scene[FerStarrySky.SkyKey] = new Filter(
                new ScreenShaderData("FilterMiniTower")
                    .UseColor(0.16f, 0.36f, 0.72f)
                    .UseOpacity(0.35f),
                EffectPriority.Medium);
        }

        _registered = true;
    }

    public override void OnWorldUnload()
    {
        DeactivateSkyAndFilter(resetSky: true);
    }

    public override void Unload()
    {
        DeactivateSkyAndFilter(resetSky: true);
        _registered = false;
    }

    internal static void SnapOffForReality() => DeactivateSkyAndFilter(resetSky: true);

    private static void DeactivateSkyAndFilter(bool resetSky)
    {
        FerStarrySky.TargetEncoreStrength = 0f;
        if (Main.dedServ || !_registered)
        {
            return;
        }

        if (SkyManager.Instance is not null)
        {
            try
            {
                CustomSky sky = SkyManager.Instance[FerStarrySky.SkyKey];
                sky?.Deactivate();
                if (resetSky)
                {
                    sky?.Reset();
                }
            }
            catch (KeyNotFoundException)
            {
            }
        }

        if (Filters.Scene is not null)
        {
            try
            {
                Filter filter = Filters.Scene[FerStarrySky.SkyKey];
                if (filter is not null && filter.IsActive())
                {
                    Filters.Scene.Deactivate(FerStarrySky.SkyKey);
                }
            }
            catch (KeyNotFoundException)
            {
            }
        }
    }
}

/// <summary>
/// Gentle-priority SceneEffect activating Fer's Starry Night sky and FilterMiniTower screen filter
/// when a local player is near her active domain.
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

        int playerDomainType = ModContent.ProjectileType<PlayerStarryDomain>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == playerDomainType && (proj.owner == player.whoAmI || Vector2.DistanceSquared(player.Center, proj.Center) <= maxRangeSq))
            {
                if (player.whoAmI == Main.myPlayer)
                {
                    FerStarrySky.TargetEncoreStrength = 1f;
                }

                return true;
            }
        }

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
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
        {
            return;
        }

        // Only one local backdrop may tint the scene. Domain gameplay remains independent.
        isActive &= !LucidDreamcoreSkySystem.OwnsSky(player);

        if (SkyManager.Instance is not null)
        {
            try
            {
                if (SkyManager.Instance[FerStarrySky.SkyKey] is FerStarrySky ferSky)
                {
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
            catch (KeyNotFoundException)
            {
            }
        }

        if (Filters.Scene is not null)
        {
            try
            {
                Filter filter = Filters.Scene[FerStarrySky.SkyKey];
                if (filter is not null)
                {
                    if (isActive)
                    {
                        if (!filter.IsActive())
                        {
                            Filters.Scene.Activate(FerStarrySky.SkyKey, player.Center);
                        }

                        float encore = FerStarrySky.TargetEncoreStrength;
                        filter.GetShader()?
                            .UseOpacity(MathHelper.Lerp(0.24f, 0.50f, encore))
                            .UseColor(
                                MathHelper.Lerp(0.18f, 0.14f, encore),
                                MathHelper.Lerp(0.38f, 0.30f, encore),
                                MathHelper.Lerp(0.74f, 0.82f, encore));
                    }
                    else if (filter.IsActive())
                    {
                        Filters.Scene.Deactivate(FerStarrySky.SkyKey);
                    }
                }
            }
            catch (KeyNotFoundException)
            {
            }
        }
    }
}
