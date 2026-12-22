using System;
using System.Collections.Generic;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.Shaders;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Visuals;

/// <summary>
/// Client-only visual orchestrator for Lucid Snapshot Case:
/// DreamcoreLiminal millennium DV/liminal dreamcore filter (36% idle / 96% drag, zero external textures)
/// mutually exclusive with FilmProjectorNoir 1920s projector transition (SepiaScreenShaderData fallback),
/// companion portrait + afterimage trail in PostDrawTiles, drifting silver emulsion,
/// four-corner glints, zero-GC projectile-erase ripples, custom DeathText damage pool,
/// battle dialogue, and 1920s 8-blade brass-charcoal shutter + subtle corner framing overlay.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class LucidRealityVisualSystem : ModSystem
{
    public const string DreamcoreFilterKey = "FracturedRefrain:LucidDreamcore";
    public const string ProjectorFilterKey = "FracturedRefrain:LucidFilmProjector";

    private const int MaxDamageNumbers = 160;
    private const int MaxEraseRipples = 24;
    private const int MaxClickRipples = 16;
    private const int CompanionFrameCount = 8;
    private const int CompanionTrailLen = 6;
    internal const int ShutterTotalTicks = 24;
    private const int ShutterClosedFrame = ShutterTotalTicks - 9;

    private struct DamagePop
    {
        public bool Active;
        public Vector2 Pos;
        public Vector2 Vel;
        public string Text;
        public int Age;
        public int MaxAge;
        public bool IsReality;
        public bool IsCrit;
        public byte ColorVariant;
    }

    private struct EraseRipple
    {
        public bool Active;
        public Vector2 Pos;
        public int Age;
        public int MaxAge;
        public float Scale;
    }

    private struct ClickRipple
    {
        public bool Active;
        public Vector2 Pos;
        public int Age;
        public int MaxAge;
    }

    private struct CompanionTrailSample
    {
        public bool Valid;
        public Vector2 Pos;
        public float Tilt;
        public int Facing;
        public int Frame;
    }

    private static readonly DamagePop[] DamagePops = new DamagePop[MaxDamageNumbers];
    private static readonly EraseRipple[] EraseRipples = new EraseRipple[MaxEraseRipples];
    private static readonly ClickRipple[] ClickRipples = new ClickRipple[MaxClickRipples];
    private static readonly CompanionTrailSample[] CompanionTrail = new CompanionTrailSample[CompanionTrailLen];

    private static int _damageCursor;
    private static int _eraseRippleCursor;
    private static int _clickRippleCursor;
    private static int _clickRippleCooldown;
    private static bool _prevMouseLeft;
    private static bool _prevMouseRight;
    private static int _companionTrailHead;
    private static int _shutterTimer;
    internal static bool RealityClosed => !Main.dedServ && !Main.gameMenu && _shutterTimer <= ShutterClosedFrame &&
        Main.LocalPlayer is { active: true, dead: false } p && p.GetModPlayer<LucidSnapshotPlayer>().RealityVisualTimer > 0;
    private static float _dreamcoreOpacity;
    private static float _projectorOpacity;
    private static float _filmOverlayAlpha;
    private static float _targetHitPulse;
    private static bool _dreamcoreFilterRegistered;
    private static bool _projectorFilterRegistered;

    public override void Load()
    {
        if (!Main.dedServ)
            LucidMetaVisuals.Load();
        if (Main.dedServ || Filters.Scene is null)
        {
            return;
        }

        try
        {
            Asset<Effect> dreamcoreAsset = ModContent.Request<Effect>("FracturedRefrain/Assets/Effects/DreamcoreLiminal", AssetRequestMode.ImmediateLoad);
            if (dreamcoreAsset is { IsLoaded: true, Value: not null })
            {
                Filters.Scene[DreamcoreFilterKey] = new Filter(new ScreenShaderData(dreamcoreAsset, "DreamcoreLiminal"), EffectPriority.Medium);
                _dreamcoreFilterRegistered = true;
            }
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn("LucidDreamcore shader load failed: " + ex.Message);
        }

        try
        {
            Asset<Effect> projAsset = ModContent.Request<Effect>(
                "FracturedRefrain/Assets/Effects/FilmProjectorNoir",
                AssetRequestMode.ImmediateLoad);
            if (projAsset is { IsLoaded: true, Value: not null })
            {
                Filters.Scene[ProjectorFilterKey] = new Filter(
                    new ScreenShaderData(projAsset, "FilmProjectorNoir"),
                    EffectPriority.High);
                _projectorFilterRegistered = true;
            }
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn("LucidFilmProjector shader load failed, falling back to SepiaScreenShaderData: " + ex.Message);
            Filters.Scene[ProjectorFilterKey] = new Filter(
                new SepiaScreenShaderData("FilterSepia").UseImage("Images/DSTNoise", 0, SamplerState.LinearWrap),
                EffectPriority.High);
            _projectorFilterRegistered = true;
        }
    }

    public override void ClearWorld()
    {
        ResetClientVisuals();
    }

    public override void OnWorldUnload()
    {
        ResetClientVisuals();
    }

    public override void Unload()
    {
        ResetClientVisuals();
        LucidMetaVisuals.Unload();
        _dreamcoreFilterRegistered = false;
        _projectorFilterRegistered = false;
    }

    private static void ResetClientVisuals()
    {
        LucidMetaVisuals.Reset();
        Array.Clear(DamagePops);
        Array.Clear(EraseRipples);
        Array.Clear(ClickRipples);
        Array.Clear(CompanionTrail);
        _damageCursor = 0;
        _eraseRippleCursor = 0;
        _clickRippleCursor = 0;
        _clickRippleCooldown = 0;
        _prevMouseLeft = false;
        _prevMouseRight = false;
        _companionTrailHead = 0;
        _shutterTimer = 0;
        _dreamcoreOpacity = 0f;
        _projectorOpacity = 0f;
        _filmOverlayAlpha = 0f;
        _targetHitPulse = 0f;

        if (!Main.dedServ && Filters.Scene is not null)
        {
            if (_dreamcoreFilterRegistered)
            {
                try
                {
                    Filter filter = Filters.Scene[DreamcoreFilterKey];
                    if (filter is not null && filter.IsActive())
                    {
                        Filters.Scene.Deactivate(DreamcoreFilterKey);
                    }
                }
                catch (KeyNotFoundException)
                {
                }
            }

            if (_projectorFilterRegistered)
            {
                try
                {
                    Filter filter = Filters.Scene[ProjectorFilterKey];
                    if (filter is not null && filter.IsActive())
                    {
                        Filters.Scene.Deactivate(ProjectorFilterKey);
                    }
                }
                catch (KeyNotFoundException)
                {
                }
            }
        }
    }

    internal static void TriggerRealityShutterClientFx(Vector2 casterWorldPos)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        _shutterTimer = ShutterTotalTicks;
        SoundEngine.PlaySound(SoundID.Camera with { Volume = 0.95f, Pitch = -0.18f }, casterWorldPos);
        SoundEngine.PlaySound(SoundID.Item37 with { Volume = 0.72f, Pitch = 0.35f }, casterWorldPos);
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.55f, Pitch = -0.45f }, casterWorldPos);

        for (int i = 0; i < 36; i++)
        {
            Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
            Dust d = Dust.NewDustPerfect(
                casterWorldPos + dir * Main.rand.NextFloat(12f, 54f),
                i % 2 == 0 ? DustID.SilverCoin : DustID.Torch,
                dir * Main.rand.NextFloat(2.5f, 7.5f),
                110,
                i % 2 == 0 ? new Color(230, 232, 240) : new Color(214, 178, 108),
                Main.rand.NextFloat(0.95f, 1.45f));
            d.noGravity = true;
        }
    }

    internal static void TriggerReleaseBurstClientFx(Vector2 worldPos)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.85f, Pitch = 0.25f }, worldPos);
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.80f, Pitch = 0.15f }, worldPos);

        for (int i = 0; i < 42; i++)
        {
            float angle = MathHelper.TwoPi * i / 42f;
            Vector2 dir = angle.ToRotationVector2();
            int dustType = (i % 3) switch
            {
                0 => DustID.DungeonSpirit,
                1 => DustID.Enchanted_Gold,
                _ => DustID.BlueCrystalShard
            };
            Dust d = Dust.NewDustPerfect(
                worldPos + dir * 18f,
                dustType,
                dir * Main.rand.NextFloat(5.2f, 11.4f),
                75,
                default,
                Main.rand.NextFloat(1.1f, 1.65f));
            d.noGravity = true;
        }
    }

    internal static void TriggerEraseDust(Vector2 worldPos)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        EraseRipples[_eraseRippleCursor] = new EraseRipple
        {
            Active = true,
            Pos = worldPos,
            Age = 0,
            MaxAge = 24,
            Scale = Main.rand.NextFloat(0.78f, 1.12f)
        };
        _eraseRippleCursor = (_eraseRippleCursor + 1) % MaxEraseRipples;

        for (int i = 0; i < 5; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(2.8f, 2.8f);
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Dust d = Dust.NewDustPerfect(worldPos, dustType, vel, 90, default, Main.rand.NextFloat(0.85f, 1.2f));
            d.noGravity = true;
        }
    }

    internal static void SpawnDamageNumber(Vector2 worldPos, int damage, bool isReality, bool isCrit)
    {
        if (Main.netMode == NetmodeID.Server || damage <= 0)
        {
            return;
        }

        DamagePop pop = new()
        {
            Active = true,
            Pos = worldPos,
            Vel = new Vector2(Main.rand.NextFloat(-1.15f, 1.15f), isCrit ? -4.2f : -3.2f),
            Text = damage.ToString("N0"),
            Age = 0,
            MaxAge = isCrit ? 52 : 42,
            IsReality = isReality,
            IsCrit = isCrit,
            ColorVariant = (byte)Main.rand.Next(3)
        };

        DamagePops[_damageCursor] = pop;
        _damageCursor = (_damageCursor + 1) % MaxDamageNumbers;

        if (!isReality)
        {
            _targetHitPulse = 1f;
            if (Main.rand.NextBool(4))
            {
                Dust d = Dust.NewDustPerfect(
                    worldPos,
                    Main.rand.NextBool() ? DustID.DungeonSpirit : DustID.Enchanted_Gold,
                    Main.rand.NextVector2Circular(2.5f, 2.5f),
                    90,
                    default,
                    1.1f);
                d.noGravity = true;
            }
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        if (_shutterTimer > 0)
        {
            _shutterTimer--;
            if (_shutterTimer == ShutterClosedFrame)
            {
                FerStarrySkySystem.SnapOffForReality();
                LucidDreamcoreSkySystem.SnapOffForReality();
            }
        }

        if (_targetHitPulse > 0f)
        {
            _targetHitPulse = MathF.Max(0f, _targetHitPulse - 0.12f);
        }

        if (_clickRippleCooldown > 0)
        {
            _clickRippleCooldown--;
        }

        bool curLeft = Main.mouseLeft;
        bool curRight = Main.mouseRight;
        bool justClicked = (curLeft && !_prevMouseLeft) || (curRight && !_prevMouseRight);
        _prevMouseLeft = curLeft;
        _prevMouseRight = curRight;

        Player local = Main.LocalPlayer;
        if (justClicked
            && _clickRippleCooldown <= 0
            && !Main.gameMenu
            && local is { active: true, dead: false, mouseInterface: false }
            && local.GetModPlayer<LucidSnapshotPlayer>().Equipped)
        {
            _clickRippleCooldown = 6;
            Vector2 mouseWorld = Main.MouseWorld;
            ClickRipples[_clickRippleCursor] = new ClickRipple
            {
                Active = true,
                Pos = mouseWorld,
                Age = 0,
                MaxAge = 24
            };
            _clickRippleCursor = (_clickRippleCursor + 1) % MaxClickRipples;

            for (int dIdx = 0; dIdx < 4; dIdx++)
            {
                Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
                Dust d = Dust.NewDustPerfect(
                    mouseWorld + dir * 4f,
                    dIdx % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold,
                    dir * Main.rand.NextFloat(1.6f, 3.2f),
                    95,
                    default,
                    Main.rand.NextFloat(0.75f, 1.05f));
                d.noGravity = true;
            }
        }

        UpdateScreenFilters();
        UpdateCompanionPhysics();
        LucidMetaVisuals.UpdateDialogue(local);
        UpdatePools();
    }

    private static void UpdateScreenFilters()
    {
        Player local = Main.LocalPlayer;
        LucidSnapshotPlayer mp = local is not null && local.active ? local.GetModPlayer<LucidSnapshotPlayer>() : null;
        bool realityActive = mp is not null && mp.RealityVisualTimer > 0;
        bool shutterClosedOrPast = _shutterTimer <= ShutterClosedFrame;
        bool equipped = mp is not null && !local.dead && mp.Equipped;
        bool dragging = equipped && mp.DragActive;
        bool hideSky = equipped && mp.HideSkyVisual;

        // 1. 1920s Film Projector filter
        float projectorTarget = realityActive && shutterClosedOrPast ? 1.0f : 0f;
        float projectorSpeed = projectorTarget > _projectorOpacity ? 0.34f : 0.08f;
        _projectorOpacity = MathHelper.Lerp(_projectorOpacity, projectorTarget, projectorSpeed);
        _filmOverlayAlpha = MathHelper.Lerp(_filmOverlayAlpha, projectorTarget, realityActive ? 0.24f : 0.07f);

        // 2. Millennium DV / Liminal Dreamcore filter (mutually exclusive with Film Projector)
        float dreamcoreTarget;
        float dreamcoreSpeed;
        if (realityActive && shutterClosedOrPast)
        {
            dreamcoreTarget = 0f;
            dreamcoreSpeed = 0.28f;
        }
        else if (dragging && !hideSky)
        {
            dreamcoreTarget = 0.96f;
            dreamcoreSpeed = 0.085f;
        }
        else if (equipped && !hideSky)
        {
            dreamcoreTarget = 0.36f;
            dreamcoreSpeed = 0.055f;
        }
        else
        {
            dreamcoreTarget = 0f;
            dreamcoreSpeed = 0.055f;
        }

        _dreamcoreOpacity = MathHelper.Lerp(_dreamcoreOpacity, dreamcoreTarget, dreamcoreSpeed);

        if (Filters.Scene is null)
        {
            return;
        }

        if (_projectorFilterRegistered)
        {
            try
            {
                Filter filter = Filters.Scene[ProjectorFilterKey];
                if (filter is not null)
                {
                    if (_projectorOpacity > 0.01f)
                    {
                        if (!filter.IsActive())
                        {
                            Filters.Scene.Activate(ProjectorFilterKey, local?.Center ?? Vector2.Zero);
                        }

                        filter.GetShader()?.UseOpacity(_projectorOpacity);
                    }
                    else if (filter.IsActive())
                    {
                        Filters.Scene.Deactivate(ProjectorFilterKey);
                    }
                }
            }
            catch (KeyNotFoundException)
            {
            }
        }

        if (_dreamcoreFilterRegistered)
        {
            try
            {
                Filter filter = Filters.Scene[DreamcoreFilterKey];
                if (filter is not null)
                {
                    if (_dreamcoreOpacity > 0.005f)
                    {
                        if (!filter.IsActive())
                        {
                            Filters.Scene.Activate(DreamcoreFilterKey, local?.Center ?? Vector2.Zero);
                        }

                        filter.GetShader()?.UseOpacity(_dreamcoreOpacity);
                    }
                    else if (filter.IsActive())
                    {
                        Filters.Scene.Deactivate(DreamcoreFilterKey);
                    }
                }
            }
            catch (KeyNotFoundException)
            {
            }
        }
    }

    private static void UpdateCompanionPhysics()
    {
        float time = (float)Main.GameUpdateCount;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p is null || !p.active || p.dead || !LucidSnapshotPlayer.HasLucidCaseEquipped(p))
            {
                if (i == Main.myPlayer)
                {
                    Array.Clear(CompanionTrail);
                    _companionTrailHead = 0;
                }
                continue;
            }

            var mp = p.GetModPlayer<LucidSnapshotPlayer>();
            bool isLocal = p.whoAmI == Main.myPlayer;
            bool isLocalDragging = isLocal && mp.DragActive;
            bool isLocalReality = isLocal && mp.RealityVisualTimer > 0;

            float hoverBob = MathF.Sin(time * 0.048f + i * 1.3f) * 7.5f;
            int desiredFacing = p.direction >= 0 ? 1 : -1;
            if (isLocalDragging)
            {
                desiredFacing = mp.DragCursorWorld.X >= p.Center.X ? 1 : -1;
            }

            Vector2 anchor = p.Center + new Vector2(-desiredFacing * 66f, -48f + hoverBob);
            bool resetTrail = false;
            if (!mp.CompanionInitialized || Vector2.DistanceSquared(mp.CompanionPos, anchor) > 900f * 900f)
            {
                mp.CompanionPos = anchor;
                mp.CompanionVel = Vector2.Zero;
                mp.CompanionTilt = 0f;
                mp.CompanionFacing = desiredFacing;
                mp.CompanionInitialized = true;
                resetTrail = true;
            }

            Vector2 toAnchor = anchor - mp.CompanionPos;
            mp.CompanionVel = mp.CompanionVel * 0.80f + toAnchor * 0.12f;
            mp.CompanionPos += mp.CompanionVel;

            float targetTilt = Math.Clamp(p.velocity.X * 0.025f + mp.CompanionVel.X * 0.024f, -0.34f, 0.34f);
            if (isLocalDragging)
            {
                Vector2 aimDir = (mp.DragCursorWorld - mp.CompanionPos).SafeNormalize(Vector2.UnitX * desiredFacing);
                targetTilt = Math.Clamp(aimDir.X * 0.22f, -0.32f, 0.32f);
            }

            mp.CompanionTilt = MathHelper.Lerp(mp.CompanionTilt, targetTilt, 0.14f);
            mp.CompanionFacing = desiredFacing;

            if (isLocal)
            {
                if (resetTrail)
                {
                    Array.Clear(CompanionTrail);
                    _companionTrailHead = 0;
                }

                _companionTrailHead = (_companionTrailHead + 1) % CompanionTrailLen;
                CompanionTrail[_companionTrailHead] = new CompanionTrailSample
                {
                    Valid = true,
                    Pos = mp.CompanionPos,
                    Tilt = mp.CompanionTilt,
                    Facing = mp.CompanionFacing,
                    Frame = GetCompanionFrame(p, isLocalDragging, isLocalReality)
                };
            }

            if (isLocalDragging && Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustPerfect(
                    mp.CompanionPos + Main.rand.NextVector2Circular(22f, 28f),
                    Main.rand.NextBool() ? DustID.DungeonSpirit : DustID.Enchanted_Gold,
                    new Vector2(0f, -0.7f) + Main.rand.NextVector2Circular(0.6f, 0.4f),
                    90,
                    default,
                    Main.rand.NextFloat(0.75f, 1.05f));
                d.noGravity = true;
            }
        }
    }

    private static void UpdatePools()
    {
        for (int i = 0; i < MaxDamageNumbers; i++)
        {
            ref DamagePop pop = ref DamagePops[i];
            if (!pop.Active)
            {
                continue;
            }

            pop.Age++;
            pop.Pos += pop.Vel;
            pop.Vel.Y *= 0.92f;
            pop.Vel.X *= 0.95f;
            if (pop.Age >= pop.MaxAge)
            {
                pop.Active = false;
            }
        }

        for (int i = 0; i < MaxEraseRipples; i++)
        {
            ref EraseRipple ripple = ref EraseRipples[i];
            if (!ripple.Active)
            {
                continue;
            }

            ripple.Age++;
            if (ripple.Age >= ripple.MaxAge)
            {
                ripple.Active = false;
            }
        }

        for (int i = 0; i < MaxClickRipples; i++)
        {
            ref ClickRipple ripple = ref ClickRipples[i];
            if (!ripple.Active)
            {
                continue;
            }

            ripple.Age++;
            if (ripple.Age >= ripple.MaxAge)
            {
                ripple.Active = false;
            }
        }
    }

    private static int GetCompanionFrame(Player player, bool isDragging, bool isReality)
    {
        if (isDragging || isReality)
        {
            return 4 + (int)((Main.GameUpdateCount / 6) % 4);
        }

        return (int)((Main.GameUpdateCount / 9 + (uint)player.whoAmI) % 4);
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        if (!ModVfxAssets.TryGet(ModVfxAssets.FerCompanionStarry, out Texture2D portraitTex))
        {
            return;
        }

        int frameHeight = portraitTex.Height / CompanionFrameCount;
        if (frameHeight <= 0)
        {
            return;
        }

        bool hasBloom = ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex);
        bool hasFlare = ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flareTex);
        bool hasFlare8 = ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D flare8Tex);

        SpriteBatch sb = Main.spriteBatch;
        float time = (float)Main.GameUpdateCount;
        Vector2 origin = new(portraitTex.Width * 0.5f, frameHeight * 0.5f);

        // Pass A (LinearClamp): soft backdrop glow & rotating 8-point halo behind companion.
        if (hasBloom || hasFlare8)
        {
            bool begun = false;
            try
            {
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullCounterClockwise,
                    null,
                    Main.GameViewMatrix.TransformationMatrix);
                begun = true;

                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    Player p = Main.player[i];
                    if (p is null || !p.active || p.dead || !LucidSnapshotPlayer.HasLucidCaseEquipped(p))
                    {
                        continue;
                    }

                    var mp = p.GetModPlayer<LucidSnapshotPlayer>();
                    if (!mp.CompanionInitialized)
                    {
                        continue;
                    }

                    Vector2 drawPos = mp.CompanionPos - Main.screenPosition;
                    bool isLocal = p.whoAmI == Main.myPlayer;
                    bool isReality = isLocal && mp.RealityVisualTimer > 0;
                    bool isDragging = isLocal && mp.DragActive;
                    float auraPulse = 1f + 0.04f * MathF.Sin(time * 0.06f + i);

                    if (hasBloom)
                    {
                        Color auraColor = isReality
                            ? new Color(186, 182, 174, 0) * 0.22f
                            : (isDragging ? new Color(145, 171, 255, 0) * 0.45f : new Color(141, 155, 243, 0) * 0.26f);
                        sb.Draw(
                            bloomTex,
                            drawPos + new Vector2(0f, 4f),
                            null,
                            auraColor,
                            0f,
                            bloomTex.Size() * 0.5f,
                            0.46f * auraPulse,
                            SpriteEffects.None,
                            0f);
                    }

                    if (isDragging && hasFlare8)
                    {
                        sb.Draw(
                            flare8Tex,
                            drawPos,
                            null,
                            new Color(255, 236, 206, 0) * 0.36f,
                            time * 0.018f,
                            flare8Tex.Size() * 0.5f,
                            0.40f * auraPulse,
                            SpriteEffects.None,
                            0f);
                    }
                }
            }
            finally
            {
                if (begun)
                {
                    sb.End();
                }
            }
        }

        // Pass B (PointClamp): crisp 1:1 2x2 pixel-art companion sprite & 6-slot afterimage trail.
        {
            bool begun = false;
            try
            {
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.PointClamp,
                    DepthStencilState.None,
                    RasterizerState.CullCounterClockwise,
                    null,
                    Main.GameViewMatrix.TransformationMatrix);
                begun = true;

                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    Player p = Main.player[i];
                    if (p is null || !p.active || p.dead || !LucidSnapshotPlayer.HasLucidCaseEquipped(p))
                    {
                        continue;
                    }

                    var mp = p.GetModPlayer<LucidSnapshotPlayer>();
                    if (!mp.CompanionInitialized)
                    {
                        continue;
                    }

                    Vector2 drawPos = mp.CompanionPos - Main.screenPosition;
                    bool isLocal = p.whoAmI == Main.myPlayer;
                    bool isReality = isLocal && mp.RealityVisualTimer > 0;
                    bool isDragging = isLocal && mp.DragActive;
                    SpriteEffects fx = mp.CompanionFacing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                    if (isLocal && !isReality && (isDragging || p.velocity.Length() > 4.5f))
                    {
                        for (int layer = 0; layer < 3; layer++)
                        {
                            int backSteps = 1 + layer * 2;
                            int sampleIdx = ((_companionTrailHead - backSteps) % CompanionTrailLen + CompanionTrailLen) % CompanionTrailLen;
                            ref readonly CompanionTrailSample sample = ref CompanionTrail[sampleIdx];
                            if (!sample.Valid)
                            {
                                continue;
                            }

                            int clampedSampleFrame = Math.Clamp(sample.Frame, 0, CompanionFrameCount - 1);
                            Rectangle sampleRect = new(0, clampedSampleFrame * frameHeight, portraitTex.Width, frameHeight);
                            Color trailColor = layer == 1
                                ? new Color(255, 236, 206, 0) * (0.24f - layer * 0.055f)
                                : new Color(145, 171, 255, 0) * (0.28f - layer * 0.065f);
                            SpriteEffects trailFx = sample.Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                            sb.Draw(
                                portraitTex,
                                sample.Pos - Main.screenPosition,
                                sampleRect,
                                trailColor,
                                sample.Tilt,
                                origin,
                                1.0f,
                                trailFx,
                                0f);
                        }
                    }

                    if (isReality && RealityClosed && LucidMetaVisuals.DrawShimmer(sb, drawPos, mp.CompanionFacing, mp.CompanionTilt))
                        continue;

                    int frame = Math.Clamp(GetCompanionFrame(p, isDragging, isReality), 0, CompanionFrameCount - 1);
                    Rectangle srcRect = new(0, frame * frameHeight, portraitTex.Width, frameHeight);
                    Color tint = isReality
                        ? Color.Lerp(Color.White, new Color(216, 220, 228), 0.72f)
                        : Color.White;

                    sb.Draw(
                        portraitTex,
                        drawPos,
                        srcRect,
                        tint,
                        mp.CompanionTilt,
                        origin,
                        1.0f,
                        fx,
                        0f);
                }
            }
            finally
            {
                if (begun)
                {
                    sb.End();
                }
            }
        }

        // Pass C (LinearClamp): foreground orbiting 4-point star sparkles.
        if (hasFlare)
        {
            bool begun = false;
            try
            {
                sb.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullCounterClockwise,
                    null,
                    Main.GameViewMatrix.TransformationMatrix);
                begun = true;

                Vector2 flareOrigin = flareTex.Size() * 0.5f;
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    Player p = Main.player[i];
                    if (p is null || !p.active || p.dead || !LucidSnapshotPlayer.HasLucidCaseEquipped(p))
                    {
                        continue;
                    }

                    var mp = p.GetModPlayer<LucidSnapshotPlayer>();
                    if (!mp.CompanionInitialized)
                    {
                        continue;
                    }

                    Vector2 drawPos = mp.CompanionPos - Main.screenPosition;
                    bool isReality = p.whoAmI == Main.myPlayer && mp.RealityVisualTimer > 0;

                    for (int s = 0; s < 3; s++)
                    {
                        float ang = time * (0.032f + s * 0.008f) + s * (MathHelper.TwoPi / 3f) + i;
                        Vector2 offset = new(MathF.Cos(ang) * 40f, MathF.Sin(ang * 1.3f) * 30f - 6f);
                        float pulse = 0.45f + 0.55f * MathF.Sin(time * 0.08f + s * 2.1f);
                        Color starColor = isReality
                            ? new Color(220, 224, 232, 0) * (0.42f * pulse)
                            : (s == 1
                                ? new Color(255, 236, 206, 0) * (0.72f * pulse)
                                : new Color(145, 171, 255, 0) * (0.72f * pulse));

                        sb.Draw(
                            flareTex,
                            drawPos + offset,
                            null,
                            starColor,
                            ang * 0.5f,
                            flareOrigin,
                            0.095f + 0.038f * pulse,
                            SpriteEffects.None,
                            0f);
                    }
                }
            }
            finally
            {
                if (begun)
                {
                    sb.End();
                }
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Interface Logic 1");
        if (index < 0)
        {
            index = layers.Count;
        }

        layers.Insert(index, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Lucid World Overlay",
            DrawWorldOverlay,
            InterfaceScaleType.Game));

        layers.Insert(index + 1, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Lucid Screen Overlay",
            DrawScreenOverlay,
            InterfaceScaleType.None));

        int hud = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(hud >= 0 ? hud : layers.Count, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Lucid Emulsion", LucidMetaVisuals.DrawHud, InterfaceScaleType.UI));

        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Cursor");
        layers.Insert(cursor >= 0 ? cursor : layers.Count, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Lucid Battle Dialogue", LucidBattleDialogue.Draw, InterfaceScaleType.None));
    }

    private static bool DrawWorldOverlay()
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Player local = Main.LocalPlayer;
        float time = (float)Main.GameUpdateCount;

        bool hasBloom = ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex);
        bool hasFlare = ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flareTex);
        bool hasShock = ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex);


        // 1. Zero-GC projectile erasure starburst ripples (replaces static 220px wireframe circle)
        for (int i = 0; i < MaxEraseRipples; i++)
        {
            ref readonly EraseRipple ripple = ref EraseRipples[i];
            if (!ripple.Active)
            {
                continue;
            }

            float t = ripple.Age / (float)ripple.MaxAge;
            float fade = (1f - t) * (1f - t);
            Vector2 rPos = ripple.Pos - Main.screenPosition;
            float expand = (0.38f + 0.92f * MathF.Sqrt(t)) * ripple.Scale;

            if (hasShock)
            {
                sb.Draw(
                    shockTex,
                    rPos,
                    null,
                    new Color(145, 171, 255, 0) * (0.62f * fade),
                    t * 0.8f,
                    shockTex.Size() * 0.5f,
                    expand * (76f / shockTex.Width),
                    SpriteEffects.None,
                    0f);
            }

            if (hasBloom)
            {
                sb.Draw(
                    bloomTex,
                    rPos,
                    null,
                    new Color(255, 236, 206, 0) * (0.42f * fade),
                    0f,
                    bloomTex.Size() * 0.5f,
                    (1f - t * 0.35f) * ripple.Scale * (58f / bloomTex.Width),
                    SpriteEffects.None,
                    0f);
            }

            if (hasFlare)
            {
                sb.Draw(
                    flareTex,
                    rPos,
                    null,
                    new Color(238, 246, 255, 0) * (0.72f * fade),
                    t * 1.4f,
                    flareTex.Size() * 0.5f,
                    (0.55f + 0.45f * (1f - t)) * ripple.Scale * (44f / flareTex.Width),
                    SpriteEffects.None,
                    0f);
            }
        }

        // 1b. Mouse-click chromatic dispersion spatial ripples (zero-GC ClickRipples[16])
        for (int i = 0; i < MaxClickRipples; i++)
        {
            ref readonly ClickRipple click = ref ClickRipples[i];
            if (!click.Active)
            {
                continue;
            }

            float t = click.Age / (float)click.MaxAge;
            float easeOut = 1f - (1f - t) * (1f - t);
            float fade = (1f - t) * (1f - t);
            Vector2 cPos = click.Pos - Main.screenPosition;

            if (hasShock)
            {
                Vector2 shockOrigin = shockTex.Size() * 0.5f;
                float mainScale = MathHelper.Lerp(0.06f, 0.58f, easeOut);

                sb.Draw(
                    shockTex,
                    cPos + new Vector2(1.5f, -0.8f),
                    null,
                    new Color(145, 171, 255, 0) * (0.64f * fade),
                    t * 0.7f,
                    shockOrigin,
                    mainScale,
                    SpriteEffects.None,
                    0f);

                sb.Draw(
                    shockTex,
                    cPos + new Vector2(-1.5f, 0.8f),
                    null,
                    new Color(255, 236, 206, 0) * (0.58f * fade),
                    -t * 0.5f,
                    shockOrigin,
                    mainScale * 0.96f,
                    SpriteEffects.None,
                    0f);

                if (click.Age >= 4)
                {
                    float echoT = (click.Age - 4) / (float)(click.MaxAge - 4);
                    float echoEase = 1f - (1f - echoT) * (1f - echoT);
                    float echoFade = (1f - echoT) * (1f - echoT);
                    float echoScale = MathHelper.Lerp(0.05f, 0.42f, echoEase);

                    sb.Draw(
                        shockTex,
                        cPos,
                        null,
                        new Color(238, 246, 255, 0) * (0.50f * echoFade),
                        echoT * 0.9f,
                        shockOrigin,
                        echoScale,
                        SpriteEffects.None,
                        0f);
                }
            }

            if (hasFlare && click.Age < 10)
            {
                float starT = click.Age / 10f;
                float starAlpha = 1f - starT;
                sb.Draw(
                    flareTex,
                    cPos,
                    null,
                    new Color(238, 246, 255, 0) * (0.82f * starAlpha),
                    starT * 1.1f,
                    flareTex.Size() * 0.5f,
                    0.11f * (1f - starT * 0.45f),
                    SpriteEffects.None,
                    0f);
            }
        }

        // 2. Loose silver grains drift toward the dragged subject.
        if (local is not null && local.active && !local.dead)
        {
            var mp = local.GetModPlayer<LucidSnapshotPlayer>();
            LucidMetaVisuals.DrawTarget(sb, mp);
            if (mp.Equipped && mp.DragActive)
            {
                Vector2 cursorScreen = Main.MouseWorld - Main.screenPosition;
                DrawDreamCursorPointer(sb, cursorScreen, time, hasBloom, bloomTex, hasFlare, flareTex);

                Vector2 ribbonEnd = mp.DragCursorWorld - Main.screenPosition;
                if (TryGetDraggedTargetBounds(mp, out Vector2 targetCenterWorld, out float targetExtent))
                {
                    Vector2 targetScreen = targetCenterWorld - Main.screenPosition;
                    ribbonEnd = targetScreen;
                    LucidMetaVisuals.DrawFocus(sb, targetScreen, targetExtent, .75f + .25f * _targetHitPulse);
                }

                if (mp.CompanionInitialized)
                {
                    Vector2 ribbonStart = mp.CompanionPos - Main.screenPosition;
                    DrawBezierStarryRibbon(sb, ribbonStart, ribbonEnd, time, hasFlare, flareTex);
                }
            }
        }

        // 3. Vintage gold corner framing on silenced NPCs (retain TryGetGlobalNPC guard)
        if (pixel is not null)
        {
            Color cornerGold = new(216, 184, 112);
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!npc.TryGetGlobalNPC(out LucidRealitySilenceGlobalNPC silence) || silence.SilenceTimer <= 0)
                {
                    continue;
                }

                float fade = Math.Min(1f, silence.SilenceTimer / 20f);
                LucidMetaVisuals.DrawNegative(sb, npc, fade);
                Rectangle box = npc.Hitbox;
                box.Inflate(8, 8);
                Vector2 tl = new Vector2(box.Left, box.Top) - Main.screenPosition;
                Vector2 tr = new Vector2(box.Right, box.Top) - Main.screenPosition;
                Vector2 bl = new Vector2(box.Left, box.Bottom) - Main.screenPosition;
                Vector2 br = new Vector2(box.Right, box.Bottom) - Main.screenPosition;

                const float arm = 10f;
                const float thick = 2f;
                Color c = cornerGold * (0.88f * fade);
                DrawLine(sb, pixel, tl, tl + new Vector2(arm, 0f), thick, c);
                DrawLine(sb, pixel, tl, tl + new Vector2(0f, arm), thick, c);
                DrawLine(sb, pixel, tr, tr + new Vector2(-arm, 0f), thick, c);
                DrawLine(sb, pixel, tr, tr + new Vector2(0f, arm), thick, c);
                DrawLine(sb, pixel, bl, bl + new Vector2(arm, 0f), thick, c);
                DrawLine(sb, pixel, bl, bl + new Vector2(0f, -arm), thick, c);
                DrawLine(sb, pixel, br, br + new Vector2(-arm, 0f), thick, c);
                DrawLine(sb, pixel, br, br + new Vector2(0f, -arm), thick, c);
            }
        }

        // 4. Custom large DeathText damage number pool
        DynamicSpriteFont deathFont = FontAssets.DeathText.Value;
        if (deathFont is not null)
        {
            for (int i = 0; i < MaxDamageNumbers; i++)
            {
                ref readonly DamagePop pop = ref DamagePops[i];
                if (!pop.Active)
                {
                    continue;
                }

                float lifeT = pop.Age / (float)pop.MaxAge;
                float alpha = lifeT < 0.72f ? 1f : 1f - (lifeT - 0.72f) / 0.28f;
                float bounce = pop.Age < 7 ? MathHelper.Lerp(1.38f, 1.0f, pop.Age / 7f) : 1f;
                float scale = (pop.IsCrit ? 0.96f : 0.76f) * bounce;

                Color mainColor;
                Color outlineColor;
                if (pop.IsReality)
                {
                    mainColor = pop.IsCrit ? new Color(248, 224, 152) : new Color(230, 236, 244);
                    outlineColor = new Color(22, 20, 18);
                }
                else
                {
                    mainColor = pop.ColorVariant switch
                    {
                        0 => new Color(76, 232, 214),
                        1 => new Color(255, 222, 122),
                        _ => new Color(238, 246, 255)
                    };
                    if (pop.IsCrit && (pop.Age / 3) % 2 == 0)
                    {
                        mainColor = Color.Lerp(mainColor, Color.White, 0.35f);
                    }
                    outlineColor = new Color(14, 24, 52);
                }

                Vector2 textSize = deathFont.MeasureString(pop.Text);
                Vector2 origin = textSize * 0.5f;
                Vector2 drawPos = pop.Pos - Main.screenPosition;

                DrawOutlinedString(sb, deathFont, pop.Text, drawPos, mainColor * alpha, outlineColor * (alpha * 0.92f), origin, scale, thickShadow: pop.IsReality);
            }
        }

        return true;
    }

    private static bool TryGetDraggedTargetBounds(LucidSnapshotPlayer mp, out Vector2 centerWorld, out float extent)
    {
        if (mp.DragTargetKind == 1 && (uint)mp.DragTargetIndex < Main.maxNPCs)
        {
            NPC npc = Main.npc[mp.DragTargetIndex];
            if (npc.active && npc.life > 0)
            {
                centerWorld = npc.Center;
                extent = MathF.Max(npc.width, npc.height);
                return true;
            }
        }
        else if (mp.DragTargetKind == 2 && (uint)mp.DragTargetIndex < Main.maxItems)
        {
            Item item = Main.item[mp.DragTargetIndex];
            if (item.active && !item.IsAir)
            {
                centerWorld = item.Center;
                extent = MathF.Max(item.width, item.height);
                return true;
            }
        }

        centerWorld = Vector2.Zero;
        extent = 0f;
        return false;
    }

    private static void DrawDreamCursorPointer(
        SpriteBatch sb,
        Vector2 cursorScreen,
        float time,
        bool hasBloom,
        Texture2D bloomTex,
        bool hasFlare,
        Texture2D flareTex)
    {
        if (hasBloom)
        {
            sb.Draw(
                bloomTex,
                cursorScreen,
                null,
                new Color(145, 171, 255, 0) * 0.42f,
                0f,
                bloomTex.Size() * 0.5f,
                46f / bloomTex.Width,
                SpriteEffects.None,
                0f);
        }

        if (hasFlare)
        {
            float pulse = 0.9f + 0.14f * MathF.Sin(time * 0.12f);
            Vector2 flareOrigin = flareTex.Size() * 0.5f;

            sb.Draw(
                flareTex,
                cursorScreen,
                null,
                new Color(145, 171, 255, 0) * 0.78f,
                time * 0.032f,
                flareOrigin,
                (50f / flareTex.Width) * pulse,
                SpriteEffects.None,
                0f);

            sb.Draw(
                flareTex,
                cursorScreen,
                null,
                new Color(255, 236, 206, 0) * 0.85f,
                -time * 0.044f + MathHelper.PiOver4,
                flareOrigin,
                (34f / flareTex.Width) * pulse,
                SpriteEffects.None,
                0f);
        }
    }

    private static void DrawBezierStarryRibbon(
        SpriteBatch sb,
        Vector2 start,
        Vector2 end,
        float time,
        bool hasFlare,
        Texture2D flareTex)
    {
        Vector2 chord = end - start;
        float dist = chord.Length();
        if (dist < 6f)
        {
            return;
        }

        Vector2 dir = chord / dist;
        Vector2 normal = new(-dir.Y, dir.X);
        float sway = MathF.Sin(time * 0.065f) * 0.72f + MathF.Cos(time * 0.037f) * 0.28f;
        float curveAmp = Math.Clamp(dist * 0.24f, 18f, 96f);
        Vector2 control = (start + end) * 0.5f + normal * (curveAmp * sway);

        if (hasFlare)
        {
            Vector2 flareOrigin = flareTex.Size() * 0.5f;
            const int starCount = 6;
            for (int k = 0; k < starCount; k++)
            {
                float t = ((time * 0.024f) + k / (float)starCount) % 1f;
                Vector2 starPos = EvalQuadraticBezier(start, control, end, t);
                float envelope = MathF.Sin(t * MathHelper.Pi);
                Color starColor = k % 2 == 0
                    ? new Color(145, 171, 255, 0) * (0.88f * envelope)
                    : new Color(255, 236, 206, 0) * (0.92f * envelope);

                sb.Draw(
                    flareTex,
                    starPos,
                    null,
                    starColor,
                    time * 0.05f + k,
                    flareOrigin,
                    (16f + 10f * envelope) / flareTex.Width,
                    SpriteEffects.None,
                    0f);
            }
        }
    }

    private static Vector2 EvalQuadraticBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
    }

    private static bool DrawScreenOverlay()
    {
        LucidMetaVisuals.BeginHudFrame();
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null)
        {
            return true;
        }

        float sw = Main.screenWidth;
        float sh = Main.screenHeight;

        // 1. Wet glass, reflected windows and the developed negative
        if (_filmOverlayAlpha > 0.01f)
        {
            float a = _filmOverlayAlpha;
            LucidMetaVisuals.DrawRainWindow(sb, a);
        }

        // 2. 8-blade charcoal + brass mechanical iris shutter animation (24 frames)
        if (_shutterTimer > 0)
        {
            int age = ShutterTotalTicks - _shutterTimer;
            float closeFactor;
            if (age < 10)
            {
                float t = age / 9f;
                closeFactor = t * t;
            }
            else if (age <= 13)
            {
                closeFactor = 1f;
            }
            else
            {
                float t = (age - 13) / (float)(ShutterTotalTicks - 13);
                closeFactor = 1f - t * t;
            }

            if (closeFactor > 0.01f)
            {
                Vector2 center = new(sw * 0.5f, sh * 0.5f);
                float maxRadius = MathF.Sqrt(sw * sw + sh * sh) * 0.58f;
                float apertureRadius = MathHelper.Lerp(maxRadius, 0f, closeFactor);
                float bladeDepth = maxRadius * 1.15f;
                float bladeWidth = maxRadius * 1.45f;
                float twist = closeFactor * 0.42f;

                Color charcoal = new Color(16, 15, 14) * Math.Min(0.95f, closeFactor * 1.15f);
                Color brassEdge = new Color(198, 164, 98) * Math.Min(0.9f, closeFactor);

                for (int i = 0; i < 8; i++)
                {
                    float angle = i * (MathHelper.TwoPi / 8f) + twist;
                    Vector2 normal = angle.ToRotationVector2();
                    Vector2 innerPoint = center + normal * apertureRadius;
                    Vector2 bladeCenter = innerPoint + normal * (bladeDepth * 0.5f);

                    sb.Draw(
                        pixel,
                        bladeCenter,
                        new Rectangle(0, 0, 1, 1),
                        charcoal,
                        angle,
                        new Vector2(0.5f, 0.5f),
                        new Vector2(bladeDepth, bladeWidth),
                        SpriteEffects.None,
                        0f);

                    // Fine brass rim along the inner iris blade edge
                    Vector2 tangent = new(-normal.Y, normal.X);
                    DrawLine(sb, pixel, innerPoint - tangent * (bladeWidth * 0.46f), innerPoint + tangent * (bladeWidth * 0.46f), 2.2f, brassEdge);
                }
            }

            // Instantaneous silver-halide flash at closure peak (frames 9..15)
            if (age is >= 9 and <= 15)
            {
                float flashT = 1f - MathF.Abs(age - 11.5f) / 3.5f;
                float flashAlpha = Math.Clamp(flashT, 0f, 1f) * 0.78f;
                sb.Draw(pixel, new Rectangle(0, 0, (int)sw, (int)sh), new Color(248, 246, 240) * flashAlpha);
            }
        }

        return true;
    }

    private static void DrawLine(SpriteBatch sb, Texture2D pixel, Vector2 start, Vector2 end, float thickness, Color color)
    {
        Vector2 diff = end - start;
        float len = diff.Length();
        if (len < 0.5f)
        {
            return;
        }

        sb.Draw(
            pixel,
            start,
            new Rectangle(0, 0, 1, 1),
            color,
            diff.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, thickness),
            SpriteEffects.None,
            0f);
    }

    private static void DrawOutlinedString(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Vector2 pos,
        Color mainColor,
        Color outlineColor,
        Vector2 origin,
        float scale,
        bool thickShadow)
    {
        float off = thickShadow ? 2.4f : 1.6f;
        sb.DrawString(font, text, pos + new Vector2(-off, 0f), outlineColor, 0f, origin, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(off, 0f), outlineColor, 0f, origin, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(0f, -off), outlineColor, 0f, origin, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(0f, off), outlineColor, 0f, origin, scale, SpriteEffects.None, 0f);

        if (thickShadow)
        {
            sb.DrawString(font, text, pos + new Vector2(off * 1.3f, off * 1.4f), outlineColor, 0f, origin, scale, SpriteEffects.None, 0f);
        }

        sb.DrawString(font, text, pos, mainColor, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}
