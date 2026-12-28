using System;
using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

internal readonly record struct BattleSkyFrame(int Width, int Height, float Time, float Opacity,
    int Phase, int Tick, float Intensity, Vector2 Focus)
{
    // In the same unzoomed screen space as Focus. Anchors must follow the crop on ultrawide displays.
    internal Rectangle Plate { get; init; }
}

[Autoload(Side = ModSide.Client)]
public sealed class BattleSkySystem : ModSystem
{
    private BattleSky sky;

    public override void Load()
    {
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            SkyManager.Instance[BattleSky.Key] = sky = new BattleSky();
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server && !Main.gamePaused)
            sky?.Step();
    }

    public override void OnWorldUnload() => sky?.Reset();

    public override void Unload()
    {
        sky?.Reset();
        sky = null;
    }
}

internal sealed class BattleSky : CustomSky
{
    internal const string Key = "FracturedRefrain:BattleSky";
    private const string Path = "FracturedRefrain/Assets/Backgrounds/BattleSkies/";
    private readonly Asset<Texture2D> velvetSky = ModContent.Request<Texture2D>(Path + "Velvet");
    private readonly Asset<Texture2D> foundrySky = ModContent.Request<Texture2D>(Path + "Foundry");
    private bool active, firmament;
    private float time;
    private Vector2 camera, lastCenter;
    private Scene scene;

    private readonly record struct Scene(bool Velvet, Vector2 Center, int Phase, int Tick, int BrokenAt = -1);

    public override void Activate(Vector2 position, params object[] args) => active = true;
    public override void Deactivate(params object[] args) => Reset();
    public override bool IsActive() => active;

    public override void Reset()
    {
        active = firmament = false;
        time = Opacity = 0f;
        camera = lastCenter = default;
        scene = default;
    }

    // SkyManager.Update follows the world's event rate (including frozen time). Step follows combat ticks.
    public override void Update(GameTime gameTime) { }

    private static bool HasPriority(Player player) =>
        !Main.gameMenu && player is { active: true, dead: false, ghost: false, statLife: > 0 }
        && !player.ZoneTowerSolar && !player.ZoneTowerVortex && !player.ZoneTowerNebula && !player.ZoneTowerStardust
        && ShatteredFirmamentSystem.InMainWorld && !SceneVisualArbitration.IsLucidSnapshotActive
        && SkyManager.Instance[UndyingWyrmsSky.Key]?.IsActive() != true && !NPC.AnyNPCs(NPCID.MoonLordCore);

    private Scene? SelectScene(Player player)
    {
        Scene? next = null;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            Scene candidate;
            switch (npc.ModNPC)
            {
                case CrimsonSeamTailor tailor when npc.life > 0:
                    Vector2 center = tailor.InPursuit ? npc.Center : tailor.Focus;
                    if (!player.WithinRange(center, TailorRules.Radius))
                        continue;
                    candidate = new(true, npc.Center, (int)tailor.Phase, tailor.Tick, tailor.BrokenAt);
                    break;
                case ChiefEngineer { Running: true } engineer when player.WithinRange(npc.Center, 2600f):
                    candidate = new(false, npc.Center, engineer.Phase, engineer.Clock);
                    break;
                default:
                    continue;
            }
            // Retain the current fight when two arenas overlap. Start with the first ready NPC otherwise.
            if (!ModVfxAssets.TryGet(candidate.Velvet ? velvetSky : foundrySky, out _))
                continue;
            if (!active || scene.Velvet == candidate.Velvet)
                return candidate;
            next = candidate;
        }
        return next;
    }

    internal void Step()
    {
        if (!active && !Main.CurrentFrameFlags.AnyActiveBossNPC)
            return;
        Player player = Main.LocalPlayer;
        float light = HasPriority(player) ? LucidDreamcoreSkySystem.SurfaceLight(player) : 0f;
        Scene? next = light > 0f ? SelectScene(player) : null;
        bool behind = MainWorldFirmamentScene.Sky?.Enabled == true;
        var transition = BattleSkyRules.Advance(Opacity, active ? scene.Velvet : null, next?.Velvet,
            light, behind && !firmament);
        Opacity = transition.Opacity;
        if (Opacity <= 0f)
        {
            if (active)
                SkyManager.Instance.Deactivate(Key);
            return;
        }

        if (transition.TakeNext)
            scene = next.Value;
        Vector2 center = Main.screenPosition + Main.ScreenSize.ToVector2() * .5f;
        camera = !active || CutTo(center) ? center : Vector2.Lerp(camera, center, .025f);
        lastCenter = center;
        // Both skies use the final background pass. Activate moves this one to the end without duplicating it.
        if (transition.Activate)
            SkyManager.Instance.Activate(Key);
        firmament = behind;
        time += 1f / 60f;
    }

    private bool CutTo(Vector2 center) => BattleSkyRules.CameraCut(center.X - lastCenter.X,
        center.Y - lastCenter.Y, Main.screenWidth, Main.screenHeight);

    public override float GetCloudAlpha() => 1f - .8f * Opacity;

    public override Color OnTileColor(Color inColor)
    {
        if (Opacity <= 0f)
            return inColor;
        Vector3 tint = scene.Velvet ? new(1f, .89f, .98f) : new(1f, .96f, .87f);
        return new Color(inColor.ToVector3() * Vector3.Lerp(Vector3.One, tint, Opacity)) { A = inColor.A };
    }

    public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
    {
        if (minDepth != float.MinValue || Opacity <= 0f || Main.screenWidth <= 0 || Main.screenHeight <= 0 ||
            !HasPriority(Main.LocalPlayer) || !ModVfxAssets.TryGet(scene.Velvet ? velvetSky : foundrySky, out var backdrop))
            return;

        Vector2 half = Main.ScreenSize.ToVector2() * .5f;
        Vector2 center = Main.screenPosition + half;
        Vector2 offset = CutTo(center) ? Vector2.Zero : center - camera;
        Vector2 parallax = new(MathF.Tanh(offset.X / 620f), MathF.Tanh(offset.Y / 430f));
        // DrawBG already accounts for forced zoom. Only the extra world zoom moves the boss relative to the sky.
        Vector2 focus = half + (scene.Center - center) * (Main.GameViewMatrix.Zoom / Main.BackgroundViewMatrix.Zoom);
        BattleSkyFrame frame = new(Main.screenWidth, Main.screenHeight, time, Opacity, scene.Phase, scene.Tick,
            scene.Velvet ? 0f : BattleSkyRules.Heat(scene.Phase, scene.Tick), focus);
        DrawScene(batch, frame, backdrop, scene.Velvet, parallax, scene.BrokenAt);
    }

    private static void DrawScene(SpriteBatch batch, BattleSkyFrame frame, Texture2D backdrop,
        bool velvet, Vector2 parallax, int brokenAt)
    {
        var (x, y, width, height) = BattleSkyRules.Cover(frame.Width, frame.Height,
            backdrop.Width, backdrop.Height, velvet, parallax.X, parallax.Y);
        frame = frame with { Plate = new Rectangle(x, y, width, height) };
        if (velvet)
            BattleSkyStage.DrawVelvet(batch, frame, backdrop, brokenAt);
        else
            BattleSkyStage.DrawFoundry(batch, frame, backdrop);
    }
}
