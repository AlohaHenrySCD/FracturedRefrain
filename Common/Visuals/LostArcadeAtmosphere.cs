using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class LostArcadeAtmosphere : ModSystem
{
    private const string TowerKey = "FracturedRefrain:LostArcadeTower";
    private const string EchoKey = "FracturedRefrain:LostArcadeEcho";
    private Filter tower;
    private Filter echo;
    private Vector2 drift;

    public override void Load()
    {
        if (Main.dedServ || Filters.Scene == null)
            return;

        // Do not borrow the live Fer or accessory filters. Their fade-outs are independent.
        tower = new Filter(new ScreenShaderData("FilterMiniTower").UseOpacity(0f), EffectPriority.Medium);
        var effect = ModContent.Request<Effect>("FracturedRefrain/Assets/Effects/LostArcadeEcho", AssetRequestMode.ImmediateLoad);
        echo = new Filter(new ScreenShaderData(effect, "LostArcadeEcho").UseOpacity(0f), EffectPriority.Medium);
        Filters.Scene[TowerKey] = tower;
        Filters.Scene[EchoKey] = echo;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || tower == null || Filters.Scene == null)
            return;

        Player player = Main.LocalPlayer;
        if (MainWorldFirmamentScene.Sky is not { Enabled: true, Strength: > 0f } sky ||
            !MainWorldFirmamentScene.CanShow(player))
        {
            Stop();
            return;
        }

        float pulse = sky.Pulse;
        if (!tower.IsActive())
            Filters.Scene.Activate(TowerKey, player.Center);
        tower.GetShader()
            .UseColor(0.55f + 0.18f * pulse, 0.13f, 0.38f - 0.10f * pulse)
            .UseOpacity(sky.Strength * (0.21f + 0.09f * pulse));

        // A short, damped offset in screen pixels. Never sample an old render target
        // after a teleport, resize or world switch.
        Vector2 velocity = player.dead ? Vector2.Zero : player.velocity;
        Vector2 target = Vector2.Clamp(velocity * 0.30f, new Vector2(-4f), new Vector2(4f));
        drift = Vector2.Lerp(drift, target, 0.18f);
        if (!echo.IsActive())
            Filters.Scene.Activate(EchoKey, player.Center);
        echo.GetShader()
            .UseDirection(drift)
            .UseProgress(pulse)
            .UseOpacity(sky.Strength * (0.44f + 0.04f * drift.Length()));
    }

    private void Stop()
    {
        drift = Vector2.Zero;
        if (Filters.Scene == null)
            return;
        StopFilter(tower, TowerKey);
        StopFilter(echo, EchoKey);
    }

    private static void StopFilter(Filter filter, string key)
    {
        if (filter?.IsActive() != true)
            return;
        // FilterManager keeps a deactivated pass around while its global opacity fades.
        filter.GetShader().UseOpacity(0f);
        Filters.Scene.Deactivate(key);
    }

    public override void OnWorldUnload() => Stop();

    public override void Unload()
    {
        Stop();
        tower = echo = null;
    }
}

// Use the renderer's three saved positions, rotations and origins for actual motion trails.
// PlayerFrame clears this flag before FrameEffects. Never clear shadows supplied by gear.
public sealed class LostArcadeAfterimage : ModPlayer
{
    public override void FrameEffects()
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || Player.dead ||
            Player.velocity.LengthSquared() < 36f || Main.CurrentFrameFlags.AnyActiveBossNPC ||
            MainWorldFirmamentScene.Sky is not { Enabled: true, Strength: > 0.5f } ||
            !MainWorldFirmamentScene.CanShow(Player))
            return;

        Player.armorEffectDrawShadow = true;
    }
}
