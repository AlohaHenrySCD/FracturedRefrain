using System;
using System.Threading;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class LucidDreamcoreSkySystem : ModSystem
{
    private const string Key = "FracturedRefrain:LucidDreamcoreSky";
    private static LucidDreamcoreSky _sky;

    public override void Load()
    {
        if (!Main.dedServ)
        {
            _sky = new LucidDreamcoreSky();
            SkyManager.Instance[Key] = _sky;
            On_Main.GetPreferredBGStyleForPlayer += ChooseBackground;
            On_SkyManager.DrawDepthRange += DrawSky;
            On_SkyManager.ProcessTileColor += ProcessTileColor;
            On_SkyManager.ProcessCloudAlpha += ProcessCloudAlpha;
        }
    }

    // Leave the active list and updates intact so competing skies can resume at their current frame.
    private static LucidDreamcoreSky ExclusiveSky(SkyManager manager) =>
        manager == SkyManager.Instance && _sky is { Enabled: true } sky && OwnsSky(Main.LocalPlayer) ? sky : null;

    internal static bool HasSkyPriority => ExclusiveSky(SkyManager.Instance) is not null;

    private static int ChooseBackground(On_Main.orig_GetPreferredBGStyleForPlayer orig)
    {
        // Run all GlobalBackgroundStyle hooks before resolving ties for this viewer.
        int style = orig();
        return HasSkyPriority ? ModContent.GetInstance<LucidDreamcoreBackgroundStyle>().Slot : style;
    }

    private static void DrawSky(On_SkyManager.orig_DrawDepthRange orig, SkyManager self,
        SpriteBatch batch, float minDepth, float maxDepth)
    {
        if (ExclusiveSky(self) is { } sky)
            sky.Draw(batch, minDepth, maxDepth);
        else
            orig(self, batch, minDepth, maxDepth);
    }

    private static Color ProcessTileColor(On_SkyManager.orig_ProcessTileColor orig, SkyManager self, Color color) =>
        ExclusiveSky(self) is { } sky ? sky.OnTileColor(color) : orig(self, color);

    private static float ProcessCloudAlpha(On_SkyManager.orig_ProcessCloudAlpha orig, SkyManager self) =>
        ExclusiveSky(self) is { } sky ? sky.GetCloudAlpha() : orig(self);

    internal static float SurfaceLight(Player player)
    {
        float depth = player.Center.Y / 16f - (float)Main.worldSurface;
        return MathHelper.SmoothStep(1f, 0f, (depth - 8f) / 36f);
    }

    internal static bool OwnsSky(Player player)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || player.whoAmI != Main.myPlayer || !player.active)
            return false;

        // The shutter is shared by nearby viewers. The passive dream belongs only to its wearer.
        return LucidRealityVisualSystem.RealityClosed
            || (!player.dead && SurfaceLight(player) > 0f
                && player.GetModPlayer<LucidSnapshotPlayer>() is { Equipped: true, HideSkyVisual: false });
    }

    internal static void SetActive(Player player, bool active)
    {
        if (_sky is null || player.whoAmI != Main.myPlayer || active == _sky.Enabled)
            return;

        if (active)
            SkyManager.Instance.Activate(Key, player.Center);
        else
            SkyManager.Instance.Deactivate(Key);
    }

    internal static void SnapOffForReality()
    {
        if (_sky is null || Main.gameMenu)
            return;

        // Switch within the same draw pass, even if the accessory eye was closed before the shutter.
        SetActive(Main.LocalPlayer, true);
        _sky.ClearDream();
    }

    public override void OnWorldUnload() => _sky?.Reset();

    public override void Unload()
    {
        if (Interlocked.Exchange(ref _sky, null) is { } sky)
        {
            On_Main.GetPreferredBGStyleForPlayer -= ChooseBackground;
            On_SkyManager.DrawDepthRange -= DrawSky;
            On_SkyManager.ProcessTileColor -= ProcessTileColor;
            On_SkyManager.ProcessCloudAlpha -= ProcessCloudAlpha;
            sky.Reset();
            // Reload can run on a worker. Release this sky's star and city textures on the main thread.
            Main.QueueMainThreadAction(sky.Dispose);
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class LucidDreamcoreSceneEffect : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;
    public override float GetWeight(Player player) => 1f;
    public override ModSurfaceBackgroundStyle SurfaceBackgroundStyle => ModContent.GetInstance<LucidDreamcoreBackgroundStyle>();
    public override bool IsSceneEffectActive(Player player) => LucidDreamcoreSkySystem.OwnsSky(player);
    public override void SpecialVisuals(Player player, bool isActive) => LucidDreamcoreSkySystem.SetActive(player, isActive);
}

// The default -1 texture slots suppress the engine's time-of-day tinted mountain layers.
// The replacement meadow and grass use the same coordinates and opacity as the sky below.
[Autoload(Side = ModSide.Client)]
public sealed class LucidDreamcoreBackgroundStyle : ModSurfaceBackgroundStyle
{
    public override void ModifyFarFades(float[] fades, float transitionSpeed)
    {
        for (int i = 0; i < fades.Length; i++)
            fades[i] = Math.Clamp(fades[i] + (i == Slot ? transitionSpeed : -transitionSpeed), 0f, 1f);
    }

    public override bool PreDrawCloseBackground(SpriteBatch spriteBatch) => false;
}

internal sealed class LucidDreamcoreSky : CustomSky, IDisposable
{
    private const string Prefix = "FracturedRefrain/Assets/Backgrounds/Lucid/";
    private readonly record struct Layer(string Name, int X, int Y, float Parallax, float Drift)
    {
        public Asset<Texture2D> Texture { get; } = ModContent.Request<Texture2D>(Prefix + Name, AssetRequestMode.ImmediateLoad);
    }

    private readonly Layer[] _layers =
    {
        new("Sky", 0, -22, 0.025f, 0f),
        new("FarClouds", -76, 304, 0.065f, 3.8f),
        new("NearClouds", 158, 166, 0.118f, 10.2f),
        new("DayArcade", 0, 0, 0.212f, 0f),
        new("NightArcade", 0, 0, 0.219f, 0f),
        new("Meadow", -32, 210, 0.223f, 0f),
        new("Grass", 0, 360, 0.39f, 0f)
    };

    private readonly LucidDreamcoreStarlight _stars = new();
    private readonly LucidDreamcoreCity _city = new();
    private float _opacity;
    private float _anchor;
    private float _framingCenter;
    private float _cityAnchor;
    private bool _photograph;
    private float _seconds;
    internal bool Enabled { get; private set; }

    public override void Activate(Vector2 position, params object[] args)
    {
        if (!IsActive())
            _framingCenter = _anchor = Main.screenPosition.X + Main.screenWidth / 2f;
        Enabled = true;
    }

    public override void Deactivate(params object[] args) => Enabled = false;
    public override bool IsActive() => Enabled || _opacity > 0f;
    public override float GetCloudAlpha() => LucidRealityVisualSystem.RealityClosed ? 0f : 1f - _opacity;
    internal void ClearDream()
    {
        _cityAnchor = Main.screenPosition.X + Main.screenWidth / 2f;
        _photograph = true;
        _opacity = 0f;
    }

    public override void Reset()
    {
        Enabled = false;
        _photograph = false;
        _opacity = _seconds = 0f;
    }

    public override void Update(GameTime gameTime)
    {
        if (!Main.gamePaused)
        {
            _seconds += 1f / 60f;
            _framingCenter = MathHelper.Lerp(_framingCenter, Main.screenPosition.X + Main.screenWidth / 2f, 0.04f);
        }

        if (LucidRealityVisualSystem.RealityClosed)
        {
            if (!_photograph)
                ClearDream();
            return;
        }

        float target = Enabled ? LucidDreamcoreSkySystem.SurfaceLight(Main.LocalPlayer) : 0f;
        // Reveal the original dream directly, without one frame of vanilla night behind the shutter.
        _opacity = _photograph ? target : _opacity + Math.Clamp(target - _opacity, -0.05f, 0.04f);
        _photograph = false;
    }

    public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
    {
        // DrawSurfaceBG finishes with DrawRemainingDepth, after all vanilla foreground hills.
        // Keep its batch and background matrix so every layer shares a seamless horizontal wrap.
        if (minDepth != float.MinValue || Main.gameMenu || Main.dedServ || !IsActive())
            return;

        float scale = Main.screenHeight / 576f;
        float center = Main.screenPosition.X + Main.screenWidth / 2f;
        if (LucidRealityVisualSystem.RealityClosed)
        {
            _city.Draw(batch, (center - _cityAnchor) / scale, _seconds, scale);
            return;
        }
        if (_opacity <= 0f)
            return;

        float camera = (center - _anchor) / scale;
        // The two arches frame the shot. Follow long journeys without wrapping a pillar through
        // the player or repeating either arch in widescreen. The sky behind them scrolls freely.
        float framing = 144f * MathF.Tanh((center - _framingCenter) / (144f * scale));
        Color tint = Color.White * _opacity;
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Color(166, 210, 238) * _opacity);
        int width = (int)MathF.Round(1024 * scale);
        foreach (Layer layer in _layers)
        {
            Texture2D image = layer.Texture.Value;
            int y = (int)MathF.Round(layer.Y * scale);
            int height = (int)MathF.Round((layer.Y + image.Height) * scale) - y;
            if (layer.Name is "NightArcade" or "DayArcade")
            {
                bool night = layer.Name == "NightArcade";
                int margin = Math.Min(0, (Main.screenWidth - width) / 4);
                int dx = (int)MathF.Round(-framing * layer.Parallax * 0.5f);
                int origin = (night ? margin : Main.screenWidth - width - margin) + (int)MathF.Round(dx * 2 * scale);
                batch.Draw(image, new Rectangle(origin, y, width, height), tint);
                if (night)
                {
                    _stars.Update(image, _seconds, camera, dx);
                    _stars.Draw(batch, origin, width, height, tint);
                }
                continue;
            }

            int shift = (int)MathF.Round((layer.X + layer.Drift * _seconds - camera * layer.Parallax) * 0.5f);
            int x = (int)MathF.Round((Main.screenWidth - width) / 2f + (shift % 512) * 2 * scale) % width;
            for (int left = x > 0 ? x - width : x; left < Main.screenWidth; left += width)
            {
                batch.Draw(image, new Rectangle(left, y, width, height), tint);
                if (layer.Name == "NearClouds" && ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D glow))
                {
                    Color light = new Color(255, 255, 255, 0) * (_opacity * (0.13f + 0.035f * MathF.Sin(_seconds * 1.2f)));
                    int size = (int)(96 * scale);
                    batch.Draw(glow, new Rectangle(left + (int)(120 * scale), y - (int)(20 * scale), size, size), light);
                    batch.Draw(glow, new Rectangle(left + (int)(744 * scale), y - (int)(42 * scale), size, size), light);
                }
            }
        }
    }

    public void Dispose()
    {
        _stars.Dispose();
        _city.Dispose();
    }
}
