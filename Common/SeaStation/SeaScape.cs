using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

[Autoload(Side = ModSide.Client)]
public sealed class SeaScape : ModSystem
{
    private const string Key = "FracturedRefrain:SeaMirror";
    private const string Effects = "FracturedRefrain/Assets/Effects/";
    private readonly Texture2D[] skies = new Texture2D[4];
    private Texture2D train, noise;
    private SeaFrames frames;
    private bool attempted;
    internal static Texture2D Atlas { get; private set; }
    internal static bool CloseUp => ModContent.GetInstance<SeaScape>().frames?.CloseUp == true;
    internal static bool Preparing => ModContent.GetInstance<SeaScape>().frames != null && Atlas == null;
    private Filter mirror;
    private Effect horizon;
    private bool painted;

    public override void Load()
    {
        horizon = ModContent.Request<Effect>(Effects + "SeaHorizon", AssetRequestMode.ImmediateLoad).Value;
        var water = ModContent.Request<Effect>(Effects + "SeaMirror", AssetRequestMode.ImmediateLoad);
        mirror = new Filter(new ScreenShaderData(water, "Reflection").UseOpacity(0), EffectPriority.VeryHigh);
        Filters.Scene[Key] = mirror;
    }

    private Texture2D ReadSky(GraphicsDevice device, string name)
    {
        string path = Path.Combine(Main.SavePath, "SeaStation", name + ".png");
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = File.OpenRead(path);
            return Texture2D.FromStream(device, stream);
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn($"Cannot load local sea study {name}", ex);
            return null;
        }
    }

    private void LoadSkies(GraphicsDevice device)
    {
        if (noise != null) return;
        var pixels = new Color[256 * 256];
        var random = new Random(179);
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color(random.Next(256), random.Next(256), random.Next(256));
        noise = new Texture2D(device, 256, 256);
        noise.SetData(pixels);
        string[] names = ["Day", "Dusk", "First", "Blue"];
        for (int i = 0; i < skies.Length; i++) skies[i] = ReadSky(device, names[i]);
        painted = Array.TrueForAll(skies, s => s != null);
        train = ReadSky(device, "Reflection");
        mirror.GetShader().UseImage(train ?? noise, 1, SamplerState.LinearClamp);
    }

    public override void PostUpdateEverything()
    {
        if (!SeaCamera.Active || frames != null || !attempted) Stop();
        else if (!mirror.IsActive()) Filters.Scene.Activate(Key, Main.LocalPlayer.Center);
    }

    private void Stop()
    {
        if (mirror?.IsActive() == true)
        {
            mirror.GetShader().UseOpacity(0);
            Filters.Scene.Deactivate(Key);
        }
    }

    public override void OnWorldUnload()
    {
        Stop();
        Atlas = null;
        frames?.Dispose();
        frames = null;
        attempted = false;
    }

    public override void Unload()
    {
        OnWorldUnload();
        Main.QueueMainThreadAction(() =>
        {
            foreach (var sky in skies) sky?.Dispose();
            train?.Dispose();
            noise?.Dispose();
        });
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!SeaCamera.Active) return;
        Vector4 w = SeaLight.Weights(SeaVisit.Hour);
        tileColor = Color.Lerp(new Color(111, 134, 182), Color.White, w.X + .62f * w.Y + .25f * w.Z);
    }

    internal static void DrawBackground()
    {
        // The scene is locked to the same world origin as the native tiles.
        // Only the atmosphere and water are drawn here. The full-detail
        // station strips are sampled exclusively by SeaFixture.
        var batch = Main.spriteBatch;
        Main.instance.GraphicsDevice.Clear(ClearOptions.Target, new Color(7, 11, 25), 1, 0);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        if (Atlas == null) return;
        var start = new Vector2(SeaVisit.Center - 112, SeaVisit.Deck - 87) * 16 - Main.screenPosition;
        var region = new Rectangle(0, 0, SeaContext.Width, SeaContext.Height);
        batch.Draw(Atlas, start, region, Color.White, 0, Vector2.Zero, 2, SpriteEffects.None, 0);
    }

    internal void Draw()
    {
        var device = Main.instance.GraphicsDevice;
        try
        {
            if (!attempted)
            {
                attempted = true;
                frames = SeaFrames.Create(Mod, device);
            }
            if (frames != null)
            {
                Stop();
                Atlas = frames.Update();
                Main.spriteBatch.End();
                if (Atlas == null || !ModContent.GetInstance<SeaBuildingReflections>().TryBegin())
                {
                    DrawBackground();
                    if (Atlas != null) ModContent.GetInstance<SeaReflections>().Draw(Main.spriteBatch);
                }
                else
                {
                    Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                        DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
                }
                return;
            }
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn("Using the portable sea renderer", ex);
            Atlas = null;
            frames?.Dispose();
            frames = null;
        }
        LoadSkies(device);
        float hour = SeaVisit.Hour;
        Vector4 weights = SeaLight.Weights(hour);
        var origin = new Vector2(SeaVisit.Center, SeaVisit.Deck + 1) * 16;
        var anchor = Vector2.Transform(origin - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        float line = anchor.Y / Main.screenHeight;
        float tile = 16 * Main.GameViewMatrix.Zoom.Y / Main.screenHeight;
        float dx = (Main.screenWidth * .5f - anchor.X) / Main.screenHeight;
        float aspect = Main.screenWidth / (float)Main.screenHeight;
        float dawn = SeaLight.Dawn(hour >= 103 ? hour - 120 : hour);
        horizon.Parameters["weights"].SetValue(weights);
        horizon.Parameters["phase"].SetValue(new Vector4(hour, Main.GameUpdateCount / 60f, dawn, painted ? 1 : 0));
        horizon.Parameters["view"].SetValue(new Vector4(aspect, line, dx * .012f, SeaLight.Night(weights)));

        float passage = (hour - 103) / 1.1f;
        float width = tile * 224 / aspect;
        float left = anchor.X / Main.screenWidth + (passage * 2 - 1.5f) * width;
        float fade = SeaLight.Smooth(0, .12f, passage) * (1 - SeaLight.Smooth(.88f, 1, passage));
        mirror.GetShader().UseProgress(hour).UseOpacity(1).UseDirection(new Vector2(line, tile))
            .UseImageOffset(new Vector2(left, width)).UseIntensity(train == null ? 0 : fade);

        // Finish the vanilla background, then restore the world batch before tiles.
        SpriteBatch batch = Main.spriteBatch;
        batch.End();
        batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, horizon);
        for (int i = 0; i < skies.Length; i++)
        {
            device.Textures[i + 1] = skies[i] ?? noise;
            device.SamplerStates[i + 1] = SamplerState.LinearClamp;
        }
        batch.Draw(noise, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.White);
        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
    }
}
