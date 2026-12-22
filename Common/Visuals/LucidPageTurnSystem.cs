using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

/// <summary>Peels the live world render target back from the lower right. UI remains in place.</summary>
[Autoload(Side = ModSide.Client)]
public sealed class LucidPageTurnSystem : ModSystem
{
    private const string FilterKey = "FracturedRefrain:LucidPageTurn";
    private const string Layers = "FracturedRefrain/Assets/Backgrounds/Lucid/";
    private Filter _filter;

    public override void Load()
    {
        if (Main.dedServ || Filters.Scene is null)
            return;

        try
        {
            var effect = ModContent.Request<Effect>("FracturedRefrain/Assets/Effects/LucidPageTurn", AssetRequestMode.ImmediateLoad);
            var shader = new ScreenShaderData(effect, "LucidPageTurn")
                .UseImage(ModContent.Request<Texture2D>(Layers + "Sky"), 0, SamplerState.PointClamp)
                .UseImage(ModContent.Request<Texture2D>(Layers + "NearClouds"), 1, SamplerState.PointClamp)
                .UseImage(ModContent.Request<Texture2D>(Layers + "Meadow"), 2, SamplerState.PointClamp)
                .UseOpacity(0f);
            _filter = new Filter(shader, EffectPriority.VeryHigh);
            Filters.Scene[FilterKey] = _filter;
        }
        catch (Exception ex)
        {
            _filter = null;
            Mod.Logger.Warn("Page curl unavailable. Keeping the paper overlay. " + ex.Message);
        }
    }

    public override void PostUpdateEverything()
    {
        if (_filter == null || Filters.Scene == null)
            return;

        Player player = Main.LocalPlayer;
        int remaining = !Main.gameMenu && player is { active: true, dead: false }
            ? player.GetModPlayer<LucidSnapshotPlayer>().PageTimer : 0;
        if (remaining <= 0)
        {
            Stop();
            return;
        }

        if (!_filter.IsActive())
            Filters.Scene.Activate(FilterKey, player.Center);

        // Reflect across the fold in screen pixels, then convert back to UVs.
        float inverseAspect = Main.screenHeight / (float)Math.Max(1, Main.screenWidth);
        var normal = new Vector2(0.65f * inverseAspect, 0.35f);
        Vector2 reflection = new Vector2(normal.X * inverseAspect, normal.Y) * (2f / normal.LengthSquared());
        float sweep = MathHelper.Clamp((90 - remaining) / 66f, 0f, 1f);
        _filter.GetShader().UseDirection(reflection)
            .UseProgress(MathHelper.SmoothStep(1.04f, -0.24f, sweep))
            .UseOpacity(MathHelper.SmoothStep(0f, 1f, remaining / 24f));
    }

    private void Stop()
    {
        if (_filter == null || !_filter.IsActive() || Filters.Scene == null)
            return;
        _filter.GetShader().UseOpacity(0f);
        Filters.Scene.Deactivate(FilterKey);
    }

    public override void ClearWorld() => Stop();
    public override void OnWorldUnload() => Stop();

    public override void Unload()
    {
        Stop();
        _filter = null;
    }
}
