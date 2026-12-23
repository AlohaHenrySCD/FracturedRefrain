using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

[Autoload(Side = ModSide.Client)]
public sealed class SteelView : ModSystem
{
    // Each street texture spans only 64 tiles. Evict after the last batch has flushed,
    // never while a texture might still be queued in a deferred SpriteBatch.
    private sealed class Scene : SteelScene
    {
        private readonly Dictionary<Image, (Texture2D Texture, ulong Used)> cache = new();
        private readonly List<Image> expired = new();

        protected override void Draw(Image image, Rectangle dest, Rectangle source, Color tint)
        {
            var graphics = Main.instance.GraphicsDevice;
            if (graphics.IsDisposed || graphics.GraphicsDeviceStatus != GraphicsDeviceStatus.Normal) return;
            if (image.Layer == Layer.Solid)
            {
                Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, dest, source, tint);
                return;
            }
            if (!cache.TryGetValue(image, out var item) || item.Texture.IsDisposed)
            {
                item.Texture = new Texture2D(graphics, image.Width, image.Height);
                try { item.Texture.SetData(image.Render()); }
                catch
                {
                    item.Texture.Dispose();
                    throw;
                }
            }
            cache[image] = (item.Texture, Main.GameUpdateCount);
            Main.spriteBatch.Draw(item.Texture, dest, source, tint);
        }

        internal void Trim(bool all)
        {
            foreach (var (image, item) in cache)
                if (all || Main.GameUpdateCount - item.Used > 180)
                    expired.Add(image);
            foreach (Image key in expired)
            {
                cache[key].Texture.Dispose();
                cache.Remove(key);
            }
            expired.Clear();
        }
    }

    private static readonly Scene Cityscape = new();
    private static float tracks;
    internal static void TrackVibration(float strength) => tracks = Math.Clamp(strength, 0f, 1f);
    private static Point Camera => Main.screenPosition.ToPoint();
    private static Rectangle View => Rectangle.Union(StarTideBackdrop.VisibleArea(), new(0, 0, Main.screenWidth, Main.screenHeight));
    internal static float City => HarborSystem.HasSteel ?
        MathHelper.SmoothStep(0, 1, 1 + Math.Min(Main.LocalPlayer.Center.X / 16 - SteelMap.Coast,
            SteelMap.Quay - Main.LocalPlayer.Center.X / 16) / 38f) : 0;

    internal static void Background(Rectangle view) => Cityscape.Background(Camera, view, SteelClock.Display, City);
    internal static void Street() => Cityscape.Street(Camera, View, SteelClock.Display, Color.White);
    internal static void Wall(int id, Point camera) => Cityscape.Wall(id, camera, SteelClock.Display, tracks);
    internal static void Opening(int id, Point camera, float reveal) => Cityscape.Opening(id, camera, SteelClock.Display, reveal);
    internal static void Surround(int id, Point camera, float reveal) =>
        Cityscape.Surround(id, camera, View, SteelClock.Display, reveal);

    public override void ClearWorld() => tracks = 0;
    private GraphicsDevice device;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server) return;
        Attach(Main.instance.GraphicsDevice);
    }

    internal void Attach(GraphicsDevice graphics)
    {
        device = graphics;
        device.DeviceResetting += Reset;
        device.DeviceReset += Reset;
        device.DeviceLost += Reset;
    }

    private static void Reset(object sender, EventArgs args) => Cityscape.Trim(true);

    public override void Unload()
    {
        if (device == null) return;
        device.DeviceResetting -= Reset;
        device.DeviceReset -= Reset;
        device.DeviceLost -= Reset;
        device = null;
        OnWorldUnload();
    }

    public override void OnWorldUnload() => Main.QueueMainThreadAction(() => Cityscape.Trim(true));

    internal static float Tracks(int alert, int age) => alert == 3 && age >= 150
        ? .65f + .3f * (float)Math.Sin(age * .06) : 0;

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !HarborMap.Active || !HarborSystem.HasSteel)
            return;
        if (Main.GameUpdateCount % 60 == 0)
            Cityscape.Trim(false);
        var visit = Main.LocalPlayer.GetModPlayer<HarborPlayer>();
        if (visit.Region != SteelMap.Region)
            return;
        int alert = SteelLawSystem.Alert, age = SteelLawSystem.AlertAge;
        if (alert == 3 && NPC.AnyNPCs(SteelUnit.Types[3]))
            TrackVibration(Tracks(alert, age));
        else
            TrackVibration(0);
        if (visit.Room == 26 || visit.Room < 0 && Main.LocalPlayer.WithinRange(SteelRooms.Door(26).ToWorldCoordinates(), 1200))
        {
            if (alert < 3 && SteelClock.Display % 1800 == 166)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -.85f, Volume = .4f });
            if (tracks > 0 && (age - 150) % 44 == 0)
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -.9f, Volume = .13f });
        }
        if (SteelRooms.Contains(visit.Room))
        {
            Rectangle hall = SteelRooms.Hall(visit.Room);
            for (int x = hall.Left + 2; x < hall.Right; x += 6)
                Lighting.AddLight(x, hall.Bottom - 4, 1f, .85f, .69f);
        }
        else
            for (int id = SteelRooms.First; id <= SteelRooms.Last; id++)
                Lighting.AddLight(SteelRooms.Door(id).ToWorldCoordinates(8, -48), .95f, .69f, .42f);
    }
}
