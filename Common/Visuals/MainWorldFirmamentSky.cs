using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class MainWorldFirmamentScene : ModSceneEffect
{
    private const string Key = "FracturedRefrain:MainWorldFirmament";
    internal static MainWorldFirmamentSky Sky { get; private set; }

    public override void Load()
    {
        if (Main.netMode != NetmodeID.Server)
            SkyManager.Instance[Key] = Sky = new MainWorldFirmamentSky();
    }

    public override void Unload() => Sky = null;

    // Both arcades paint their own horizon in the final background pass.
    public override SceneEffectPriority Priority => SceneEffectPriority.Environment;
    public override ModSurfaceBackgroundStyle SurfaceBackgroundStyle => ModContent.GetInstance<LucidDreamcoreBackgroundStyle>();

    public override bool IsSceneEffectActive(Player player) => CanShow(player);

    internal static bool CanShow(Player player) =>
        Main.netMode != NetmodeID.Server && !Main.gameMenu && player.whoAmI == Main.myPlayer && player.active &&
        ShatteredFirmamentSystem.FirmamentShattered && ShatteredFirmamentSystem.InMainWorld &&
        LucidDreamcoreSkySystem.SurfaceLight(player) > 0f && !LucidDreamcoreSkySystem.OwnsSky(player) &&
        SkyManager.Instance[UndyingWyrmsSky.Key]?.IsActive() != true &&
        SkyManager.Instance[FerStarrySky.SkyKey]?.IsActive() != true;

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer || isActive == Sky.Enabled)
            return;
        if (isActive)
            SkyManager.Instance.Activate(Key);
        else
            SkyManager.Instance.Deactivate(Key);
    }
}

internal sealed class MainWorldFirmamentSky : CustomSky
{
    private const string Prefix = "FracturedRefrain/Assets/VFX/vfx_firmament_";
    private readonly LostArcadeBackdrop backdrop = new();
    private readonly Asset<Texture2D> glass = ModContent.Request<Texture2D>(Prefix + "glass");
    private readonly Asset<Texture2D> shards = ModContent.Request<Texture2D>(Prefix + "shards");

    // Bright tips in glass texture pixels, ordered around the breach.
    private static readonly Vector2[] Tips =
    [
        new(682, 491), new(750, 351), new(997, 409), new(1181, 444),
        new(1088, 566), new(1051, 601), new(947, 643), new(802, 582)
    ];

    internal bool Enabled { get; private set; }
    internal float Pulse => LostArcadeBackdrop.Pulse(seconds);
    internal float Strength => Opacity * (Main.CurrentFrameFlags.AnyActiveBossNPC ? 0.35f : 1f);
    private float cameraCenter;
    private float seconds;

    public override void Activate(Vector2 position, params object[] args)
    {
        Enabled = true;
        cameraCenter = Main.screenPosition.X + Main.screenWidth * 0.5f;
    }

    public override void Deactivate(params object[] args)
    {
        Enabled = false;
        Opacity = 0f;
    }

    public override void Reset()
    {
        Enabled = false;
        Opacity = cameraCenter = seconds = 0f;
    }

    public override bool IsActive() => Enabled;
    public override float GetCloudAlpha() => 1f - Opacity;

    public override Color OnTileColor(Color inColor)
    {
        // Preserve unlit blocks and the input alpha. No light is injected into the world.
        float amount = Strength * (0.14f + 0.07f * Pulse);
        if (amount <= 0f)
            return inColor;
        Vector3 rgb = inColor.ToVector3() * new Vector3(1f + amount * 0.45f, 1f - amount, 1f - amount * 0.35f);
        return new Color(rgb) { A = inColor.A };
    }

    public override void Update(GameTime gameTime)
    {
        if (!Enabled || !MainWorldFirmamentScene.CanShow(Main.LocalPlayer))
        {
            Opacity = 0f;
            return;
        }

        if (!Main.gamePaused)
        {
            seconds += 1f / 60f;
            cameraCenter = MathHelper.Lerp(cameraCenter, Main.screenPosition.X + Main.screenWidth * 0.5f, 0.04f);
        }
        // Follow the ground fade immediately on descent, including teleports underground.
        Opacity = Math.Min(Opacity + 0.045f, LucidDreamcoreSkySystem.SurfaceLight(Main.LocalPlayer));
    }

    public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
    {
        // DrawRemainingDepth follows vanilla hills. A shutter or battle can claim this same frame.
        if (minDepth != float.MinValue || Opacity <= 0f || Main.screenWidth <= 0 || Main.screenHeight <= 0 ||
            !MainWorldFirmamentScene.CanShow(Main.LocalPlayer))
            return;

        float limit = Main.screenWidth * 0.08f;
        float offset = Main.screenPosition.X + Main.screenWidth * 0.5f - cameraCenter;
        float altitude = Utils.GetLerpValue((float)Main.worldSurface * 16f, 52 * 16f, Main.LocalPlayer.Center.Y, true);
        backdrop.Draw(batch, Opacity, seconds, limit * MathF.Tanh(offset / limit), altitude);
    }

    // Glass and shards belong only to the initial shatter and debug replays.
    private static float Wrap(float x) => x - MathF.Floor(x);

    internal void DrawGlass(SpriteBatch batch, Vector2 focus, float zoom, float fade, float time)
    {
        if (fade <= 0)
            return;
        Texture2D map = glass.Value;
        float scale = zoom * Math.Max(Main.screenWidth / (float)map.Width, Main.screenHeight / (float)map.Height);
        batch.Draw(map, focus, null, Color.White * fade, 0, map.Size() * 0.5f, scale, SpriteEffects.None, 0);

        // A single glint travels along the broken rim.
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            return;
        float sweep = Wrap(time * 0.11f) * Tips.Length;
        Vector2 offset = Tips[(int)sweep] - map.Size() * 0.5f;
        float pulse = MathF.Sin(MathHelper.Pi * Wrap(sweep));
        batch.Draw(flare, focus + offset * scale, null, new Color(171, 243, 255, 0) * (fade * pulse * pulse),
            time * 0.31f, flare.Size() * 0.5f, scale * (0.21f + 0.36f * pulse), SpriteEffects.None, 0);
    }

    internal void DrawShard(SpriteBatch batch, int i, Vector2 p, float size, float phase, float opacity)
    {
        Rectangle cell = new(i % 4 * 128, i / 4 % 4 * 128, 128, 128);
        Vector2 scale = new Vector2(0.14f + 0.86f * MathF.Abs(MathF.Cos(phase)), 1) * (size / 128);
        batch.Draw(shards.Value, p, cell, Color.White * opacity, phase * 0.64f, new Vector2(64), scale, SpriteEffects.None, 0);
    }
}
