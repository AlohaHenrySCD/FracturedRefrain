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
    private const string Layers = "FracturedRefrain/Assets/Backgrounds/Lucid/";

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
            LucidFilterPriority.Page.Bind(shader);
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn("Page curl unavailable. Keeping the paper overlay. " + ex.Message);
        }
    }

    public override void PostUpdateEverything()
    {
        Player player = Main.LocalPlayer;
        int remaining = !Main.gameMenu && player is { active: true, dead: false }
            && player.GetModPlayer<LucidSnapshotPlayer>() is { Equipped: true } mp ? mp.PageTimer : 0;
        if (remaining <= 0)
        {
            LucidFilterPriority.Page.Stop();
            return;
        }

        ScreenShaderData shader = LucidFilterPriority.Page.Show(player.Center,
            MathHelper.SmoothStep(0f, 1f, remaining / 24f));
        if (shader == null)
            return;

        // Reflect across the fold in screen pixels, then convert back to UVs.
        float inverseAspect = Main.screenHeight / (float)Math.Max(1, Main.screenWidth);
        var normal = new Vector2(0.65f * inverseAspect, 0.35f);
        Vector2 reflection = new Vector2(normal.X * inverseAspect, normal.Y) * (2f / normal.LengthSquared());
        float sweep = MathHelper.Clamp((90 - remaining) / 66f, 0f, 1f);
        shader.UseDirection(reflection).UseProgress(MathHelper.SmoothStep(1.04f, -0.24f, sweep));
    }

    public override void ClearWorld() => LucidFilterPriority.Page.Stop();
    public override void OnWorldUnload() => LucidFilterPriority.Page.Stop();
    public override void Unload() => LucidFilterPriority.Page.Clear();
}
