using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Liquid;
using Terraria.Graphics;
using Terraria.Graphics.Light;

internal static class SeabedTests
{
    // Record the real SDK DrawBlack scan without submitting sprites to a GPU.
    // Reporting full light keeps the draw call itself out of this headless test.
    private sealed class Scan(Point sample) : ILightingEngine
    {
        public bool Visited;
        public Vector3 GetColor(int x, int y)
        {
            Visited |= x == sample.X && y == sample.Y;
            return Vector3.One;
        }
        public void AddLight(int x, int y, Vector3 color) { }
        public void ProcessArea(Rectangle area) { }
        public void Rebuild() { }
        public void Clear() { }
    }

    internal static void Run(HarborPlayer diver)
    {
        const int x = HarborMap.Right + 196;
        int bed = HarborMap.Surface(x);
        var sample = new Point(x, bed + 12);
        var saved = (Main.myPlayer, diver.Player.position, Main.GameViewMatrix, Main.screenPosition,
            Main.screenWidth, Main.screenHeight, Main.drawToScreen, Main.offScreenRange, Main.tileColor,
            LiquidEdgeRenderer.Enabled, Lighting.GlobalBrightness, Lighting.Mode, Lighting.OffScreenTiles,
            Main.renderCount, Main.renderNow);
        var engine = typeof(Lighting).GetField("_activeEngine", BindingFlags.Static | BindingFlags.NonPublic);
        object previous = engine.GetValue(null);
        try
        {
            Main.myPlayer = diver.Player.whoAmI;
            diver.Player.Bottom = new Point(x, bed).ToWorldCoordinates(8, 0);
            Color sky = Color.White;
            new StarTideSystem().ModifySunLightColor(ref Main.tileColor, ref sky);
            var light = new LightMap();
            light.SetSize(64, 64);
            new TileLightScanner().ExportTo(new Rectangle(x - 32, bed - 16, 64, 64), light, default);
            light.Blur();
            if (bed != HarborMap.Sea + 64 || !WorldGen.SolidTile(x, sample.Y) ||
                light.GetMask(32, 28) != LightMaskMode.Solid || light[32, 16] == Vector3.Zero ||
                light[32, 28] != Vector3.Zero)
                throw new InvalidOperationException("Expected a lit seabed over dark solid terrain");

            var scan = new Scan(sample);
            var draw = typeof(Main).GetMethod("DrawBlack", BindingFlags.NonPublic | BindingFlags.Instance)
                .CreateDelegate<On_Main.orig_DrawBlack>();
            var main = (Main)RuntimeHelpers.GetUninitializedObject(typeof(Main));
            GC.SuppressFinalize(main);
            TimeLogger.Initialize();
            Lighting.GlobalBrightness = 1;
            LiquidEdgeRenderer.Enabled = false;
            Main.screenWidth = 1920;
            Main.screenHeight = 1080;
            Main.screenPosition = diver.Player.Center - new Vector2(960, 540);
            Main.GameViewMatrix = new SpriteViewMatrix(null);
            Main.GameViewMatrix.SetViewportOverride(new(0, 0, 1920, 1080));
            foreach (LightMode mode in Enum.GetValues<LightMode>())
            foreach (float zoom in new[] { 1f, 1.5f })
            {
                Lighting.Mode = mode;
                engine.SetValue(null, scan);
                Main.GameViewMatrix.Zoom = new Vector2(zoom);
                Main.drawToScreen = Lighting.UpdateEveryFrame;
                Main.offScreenRange = Main.drawToScreen ? 0 : 192;
                scan.Visited = false;
                draw(main, false);
                if (scan.Visited)
                    throw new InvalidOperationException("SDK now scans the deep seabed without force");
                StarTideSystem.DrawBlack(draw, main, false);
                if (!scan.Visited)
                    throw new InvalidOperationException($"Missing seabed mask, mode={mode}, zoom={zoom}");
            }
            diver.Player.Center = HarborCity.Entry(0).ToWorldCoordinates();
            scan.Visited = false;
            StarTideSystem.DrawBlack(draw, main, false);
            if (scan.Visited)
                throw new InvalidOperationException("Seabed mask leaked outside the coast");
            StarTideSystem.DrawBlack(draw, main, true);
            if (!scan.Visited)
                throw new InvalidOperationException("Lost forced capture mask");
            Console.WriteLine("PASS  Seabed light decay and SDK DrawBlack scan, four lighting modes at 100% and 150% zoom");
        }
        finally
        {
            (Main.myPlayer, diver.Player.position, Main.GameViewMatrix, Main.screenPosition,
                Main.screenWidth, Main.screenHeight, Main.drawToScreen, Main.offScreenRange, Main.tileColor,
                LiquidEdgeRenderer.Enabled, Lighting.GlobalBrightness, Lighting.Mode, Lighting.OffScreenTiles,
                Main.renderCount, Main.renderNow) = saved;
            engine.SetValue(null, previous);
        }
    }
}
