using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

// The painted water already contains the original station. Keep its native
// fixture draws separate so that only the new structures get a second image.
[Autoload(Side = ModSide.Client)]
public sealed class SeaBuildingReflections : ModSystem
{
    private readonly List<(Vector2 Position, Rectangle Source)> fixtures = new();
    private RenderTarget2D buildings;
    private RenderTargetBinding[] previous;
    private Effect effect;
    private bool disabled;

    public override void Load()
    {
        effect = ModContent.Request<Effect>("FracturedRefrain/Assets/Effects/SeaBuildings",
            AssetRequestMode.ImmediateLoad).Value;
        On_Main.DoDraw_Tiles_Solid += Finish;
    }

    public override void Unload()
    {
        On_Main.DoDraw_Tiles_Solid -= Finish;
        OnWorldUnload();
    }

    public override void OnWorldUnload()
    {
        if (buildings != null) Main.QueueMainThreadAction(buildings.Dispose);
        buildings = null;
        disabled = false;
        fixtures.Clear();
    }

    // Capture the native wall, non-solid and solid passes once at screen
    // resolution. Never redraw a tile just for the mirror (hooks can emit dust).
    internal bool TryBegin()
    {
        if (disabled) return false;
        try
        {
            Begin();
            return true;
        }
        catch (Exception ex)
        {
            Restore();
            disabled = true;
            Mod.Logger.Warn("Building reflections unavailable for this visit", ex);
            return false;
        }
    }

    private void Begin()
    {
        GraphicsDevice device = Main.instance.GraphicsDevice;
        var view = device.Viewport;
        if (buildings == null || buildings.IsDisposed || buildings.Width != view.Width || buildings.Height != view.Height)
        {
            buildings?.Dispose();
            buildings = new RenderTarget2D(device, view.Width, view.Height);
        }
        fixtures.Clear();
        previous = device.GetRenderTargets();
        device.SetRenderTarget(buildings);
        device.Clear(Color.Transparent);
    }

    internal bool Defer(Vector2 position, Rectangle source)
    {
        if (previous == null) return false;
        fixtures.Add((position, source));
        return true;
    }

    internal void Restore()
    {
        if (previous == null) return;
        Main.instance.GraphicsDevice.SetRenderTargets(previous);
        previous = null;
    }

    private void Finish(On_Main.orig_DoDraw_Tiles_Solid orig, Main self)
    {
        orig(self);
        if (previous == null) return;
        Restore();

        // Back to the world target, after tile batches end and before actors.
        SpriteBatch batch = Main.spriteBatch;
        SeaScape.DrawBackground();
        batch.End();
        var deck = new Vector2(SeaVisit.Center, SeaVisit.Deck) * 16 - Main.screenPosition;
        var origin = Vector2.Transform(deck, Main.Transform);
        float zoom = Main.GameViewMatrix.Zoom.Y;
        int top = (int)(origin.Y + 23 * zoom);
        if (top >= 0 && top < buildings.Height)
        {
            float tide = SeaVisit.WaveTime * MathHelper.TwoPi / 18;
            effect.Parameters["projection"].SetValue(new Vector4(origin, zoom, tide));
            effect.Parameters["viewport"].SetValue(new Vector2(buildings.Width, buildings.Height));
            var water = new Rectangle(0, top, buildings.Width, buildings.Height - top);
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect);
            batch.Draw(buildings, water, water, Color.White);
            batch.End();
        }

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        ModContent.GetInstance<SeaReflections>().Draw(batch);
        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(buildings, Vector2.Zero, Color.White);
        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        foreach (var fixture in fixtures)
            SeaFixture.DrawFixture(batch, fixture.Position, fixture.Source);
        batch.End();
    }
}
