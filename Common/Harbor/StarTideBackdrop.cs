using System;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

[Autoload(Side = ModSide.Client)]
public sealed class StarTideSystem : ModSystem
{
    internal const string Key = "FracturedRefrain:StarTide";

    internal static bool Outdoors => Main.netMode != NetmodeID.Server && !Main.gameMenu
        && HarborMap.InRegion(Main.LocalPlayer.Center) && Main.LocalPlayer.GetModPlayer<HarborPlayer>() is { Room: < 0, InAnyArcade: false };

    public override void Load()
    {
        Overlays.Scene[Key] = new StarTideBackdrop();
        On_Main.DrawBlack += DrawBlack;
    }

    public override void Unload() => On_Main.DrawBlack -= DrawBlack;

    // The seabed is below the map midpoint but above worldSurface. Vanilla can
    // skip the entire black mask there, while TileDrawing skips unlit solids.
    // Bypass only the depth cutoff, keeping vanilla light and visibility tests.
    internal static void DrawBlack(On_Main.orig_DrawBlack orig, Main main, bool force) =>
        orig(main, force || Outdoors);

    public override void PostUpdateEverything()
    {
        if (Outdoors)
        {
            if (Overlays.Scene[Key].Mode != OverlayMode.Active)
                Overlays.Scene.Activate(Key);
        }
        else if (Overlays.Scene[Key].Mode == OverlayMode.Active)
            Overlays.Scene.Deactivate(Key);
    }

    public override void OnWorldUnload()
    {
        if (Overlays.Scene[Key].Mode == OverlayMode.Active)
            Overlays.Scene.Deactivate(Key);
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!Outdoors)
            return;
        float depth = (Main.LocalPlayer.Center.Y - StarTide.Surface) / 640f;
        tileColor = Color.Lerp(new Color(170, 183, 211), new Color(91, 137, 192), Math.Clamp(depth, 0f, 1f));
        if (SteelView.City > 0)
        {
            tileColor = Color.Lerp(tileColor, SteelScene.Light(SteelClock.Display), SteelView.City);
            backgroundColor = Color.Lerp(backgroundColor, tileColor, SteelView.City);
        }
        if (GroveView.Mist > 0)
        {
            tileColor = Color.Lerp(tileColor, new Color(154, 130, 166), GroveView.Mist);
            backgroundColor = Color.Lerp(backgroundColor, new Color(65, 47, 84), GroveView.Mist);
        }
    }
}

// RenderLayers.Background uses the world transform. It follows the vanilla cave backdrop
// but precedes walls, solid terrain, platforms, NPCs and both player draw passes.
internal sealed class StarTideBackdrop : Overlay
{
    internal static int Period => HarborSystem.HasSteel &&
        Main.LocalPlayer.Center.X / 16 is >= SteelMap.West and < SteelMap.East ? SteelMap.Current * 16 :
        HarborSystem.HasGrove &&
        Grove.InRegion((int)(Main.LocalPlayer.Center.X / 16))
        ? Grove.Current * 16 : HarborMap.Loop * 16;
    internal static ReadOnlySpan<(int X, int Floor, int Width, bool Mirror)> Hills =>
        HarborSystem.CompactQuay ? QuayHills : OldHills;

    private static readonly (int X, int Floor, int Width, bool Mirror)[] QuayHills =
    [
        (2932, 1044, 207, false), (2979, 1010, 234, false), (3036, 974, 226, true),
        (3158, 989, 146, true), (3264, 1010, 120, true)
    ];
    private static readonly (int X, int Floor, int Width, bool Mirror)[] OldHills =
    [
        (2802, HarborMap.Ground + 2, 175, false), (2908, HarborMap.Ground - 31, 232, true),
        (3262, HarborMap.Ground - 31, 194, false), (3376, HarborMap.Ground + 2, 158, true)
    ];
    private static readonly Rectangle Pixel = new(0, 0, 1, 1);
    private static readonly Color Ice = new(131, 230, 255, 0);
    private static readonly Color Pearl = new(255, 224, 171, 0);
    private static Asset<Texture2D> Art(string name) =>
        ModContent.Request<Texture2D>("FracturedRefrain/Assets/Backgrounds/Harbor/" + name);

    private readonly Asset<Texture2D> vault = Art("Vault"), veil = Art("Veil"), moon = Art("Moon");
    private readonly Asset<Texture2D> sound = Art("Sound"), sail = Art("Sail"), ocean = Art("Ocean");
    private readonly Asset<Texture2D> deep = Art("Deep"), beams = Art("Beams"), hillside = Art("Hillside");

    internal StarTideBackdrop() : base(EffectPriority.Low, RenderLayers.Background) { }
    public override bool IsVisible() => Mode == OverlayMode.Active && StarTideSystem.Outdoors;
    public override void Update(GameTime gameTime) { }
    public override void Activate(Vector2 position, params object[] args) => Mode = OverlayMode.Active;

    public override void Deactivate(params object[] args)
    {
        Opacity = 0;
        Mode = OverlayMode.FadeOut;
    }

    internal static Rectangle VisibleArea()
    {
        Vector2 inset = Main.GameViewMatrix.Translation;
        int x = (int)inset.X - 2, y = (int)inset.Y - 2;
        return new Rectangle(x, y, Main.screenWidth - x * 2, Main.screenHeight - y * 2);
    }

    public override void Draw(SpriteBatch batch)
    {
        Rectangle view = VisibleArea();
        int sea = StarTide.Surface - (int)MathF.Round(Main.screenPosition.Y);
        // Each layer advances by a whole number of repeats over one current.
        float turn = (Main.screenPosition.X + view.Center.X) % Period / Period;
        float time = Main.GlobalTimeWrappedHourly;
        float mist = GroveView.Mist;
        // Keep water visible below the city skyline when the camera straddles either coast.
        if (mist < 1 && sea > view.Top)
            DrawHorizon(batch, view, sea, turn, time);
        if (mist < 1 && sea < view.Bottom + 4)
            DrawDepths(batch, view, sea, turn, time);
        if (SteelView.City > 0)
            SteelView.Background(view);
        else if (mist > 0)
            GroveView.Background(batch, view, mist);
        if (HarborSystem.Terraced)
        {
            // Feet disappear behind the quay or inside a gallery's solid spandrel.
            // Keep this layer in the city, clear of both repeating offshore strips.
            foreach (var hill in Hills)
                Hill(batch, view, hill.X, hill.Floor, hill.Width, hill.Mirror);
        }
    }

    private void Hill(SpriteBatch batch, Rectangle view, int x, int floor, int width, bool mirror)
    {
        Point camera = Main.screenPosition.ToPoint();
        int w = width * 16, h = w / 3;
        int drift = Math.Clamp((camera.X + view.Center.X - (x * 16 + w / 2)) / 10, -96, 96);
        Rectangle target = new(x * 16 - camera.X + drift, floor * 16 - camera.Y - h, w, h);
        if (!target.Intersects(view))
            return;
        Texture2D image = hillside.Value;
        Rectangle source = new(0, 0, image.Width, 656);
        batch.Draw(image, target, source, new Color(206, 207, 252) * .92f, 0, Vector2.Zero,
            mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    // Draw into runs of surviving glass, behind all stairs, furniture and actors.
    // No screen capture or remote room is needed to see the harbour from inside.
    internal void DrawWindows(SpriteBatch batch, Rectangle room)
    {
        static byte Pane(Tile t) => t.WallType == WallID.BlueStainedGlass &&
            t.IsWallFullbright && !t.IsWallInvisible &&
            t.WallColor is PaintID.DeepSkyBluePaint or PaintID.DeepTealPaint ? t.WallColor : (byte)0;

        Point camera = Main.screenPosition.ToPoint();
        int shift = (int)(Main.GlobalTimeWrappedHourly * 6);
        int end = Math.Min(room.Right, (camera.X + Main.screenWidth) / 16 + 1);
        for (int x = Math.Max(room.Left, camera.X / 16); x < end; x++)
        for (int y = room.Top; y < room.Bottom; y++)
        {
            byte tint = Pane(Main.tile[x, y]);
            if (tint == 0)
                continue;
            int start = y;
            while (y + 1 < room.Bottom && Pane(Main.tile[x, y + 1]) == tint)
                y++;
            bool sky = tint == PaintID.DeepSkyBluePaint;
            Texture2D tex = sky ? vault.Value : ocean.Value;
            int height = (y - start + 1) * 16;
            int sample = Math.Min(tex.Height, sky ? height : height / 2);
            int u = (x * 8 + (sky ? 0 : shift)) % tex.Width;
            // Split at the seam: the world batch clamps samples beyond the texture.
            int cells = Math.Min(8, tex.Width - u);
            Rectangle target = new(x * 16 - camera.X, start * 16 - camera.Y, cells * 2, height);
            Rectangle src = new(u, sky ? tex.Height - sample : 0, cells, sample);
            batch.Draw(tex, target, src, Color.White);
            if (cells < 8)
            {
                target.X += target.Width;
                src.X = 0;
                src.Width = 8 - cells;
                target.Width = src.Width * 2;
                batch.Draw(tex, target, src, Color.White);
            }
        }
    }

    private static float Wrap(float x) => x - MathF.Floor(x);

    private static void Repeat(SpriteBatch batch, Texture2D image, Rectangle view, int y,
        int width, int height, float phase, Color tint)
    {
        int start = view.Left - (int)(Wrap(phase) * width);
        for (int x = start; x < view.Right; x += width)
            batch.Draw(image, new Rectangle(x, y, width, height), tint);
    }

    private void DrawHorizon(SpriteBatch batch, Rectangle view, int sea, float turn, float time)
    {
        int h = view.Height;
        int horizon = Math.Min(sea - 60, view.Top + (int)(h * 0.39f + Math.Clamp((sea - view.Center.Y) * 0.08f, 0, h * 0.44f)));
        int sky = Math.Max(horizon - view.Top, h * 2 / 5);
        int top = horizon - sky;
        float drift = MathF.Sin(turn * MathHelper.TwoPi);
        int moonX = view.Left + (int)(view.Width * (0.28f - drift * 0.05f));
        if (horizon > view.Top)
        {
            Repeat(batch, vault.Value, view, top, view.Width * 11 / 10, sky, 0.05f + 0.04f * drift, Color.White);
            int glow = (int)(sky * (0.76f + 0.035f * MathF.Sin(time * 0.17f)));
            Repeat(batch, veil.Value, view, top, view.Width, glow, turn + time / 180f, Color.White * 0.54f);
            HarborAurora.DrawCurtains(batch, view, top, sky, turn, time);
            Glints(batch, view, top, sky, drift * 0.09f, time, false);
            int size = h / 3;
            batch.Draw(moon.Value, new Rectangle(moonX - size / 2, top + sky * 2 / 5 - size / 2, size, size), Color.White);
        }

        int water = Math.Min(sea - horizon, h * 3 / 4);
        Repeat(batch, ocean.Value, view, horizon, h * 3 / 2, water, turn + time / 144f, Color.White);
        HarborAurora.DrawReflections(batch, view, horizon, water, time);
        for (int i = 0; i < 88; i++)
        {
            float distance = i / 88f;
            float shimmer = 0.5f + 0.5f * MathF.Sin(time * 2.6f + i * 5.1f);
            int x = moonX + (int)(MathF.Cos(i * 29f + time * 0.54f) * (0.01f + distance * 0.07f) * h);
            int y = horizon + (int)(distance * water);
            int width = 4 + (int)(h * 0.042f * (distance + 0.35f) * shimmer);
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x - width / 2, y, width, 2), Pixel,
                Pearl * (0.15f + shimmer * 0.32f));
        }
        int islands = h * 3 / 10;
        Repeat(batch, sound.Value, view, horizon - islands * 106 / 160, islands * 8, islands, turn, Color.White);
        for (int i = 0; i < 6; i++)
        {
            int width = (int)(h * (0.052f + i * 0.015f));
            int height = width * 4 / 5;
            float course = i * 0.38197f - turn - time * (3 + i) / 1800;
            int x = view.Left + (int)(Wrap(course) * (view.Width + width)) - width;
            int y = horizon + (int)(water * (0.18f + i * 0.091f) + 2 * MathF.Sin(time * 1.4f + i));
            batch.Draw(sail.Value, new Rectangle(x, y - height * 15 / 16, width, height), Color.White);
            batch.Draw(sail.Value, new Rectangle(x, y, width, height / 3), null, Color.White * 0.18f,
                0, Vector2.Zero, SpriteEffects.FlipVertically, 0);
        }
    }

    private void DrawDepths(SpriteBatch batch, Rectangle view, int sea, float turn, float time)
    {
        const int height = 896;
        int start = sea - (int)((sea - view.Top) * 0.61f);
        start = view.Top + (start - view.Top) % height;
        if (start > view.Top)
            start -= height;
        for (int y = start; y < view.Bottom; y += height)
        {
            int skip = Math.Max(0, sea - y);
            if (skip >= height)
                continue;
            int left = view.Left - (int)(turn * 2048);
            for (int x = left; x < view.Right; x += 2048)
                batch.Draw(deep.Value, new Rectangle(x, y + skip, 2048, height - skip),
                    new Rectangle(0, skip / 2, 1024, 448 - skip / 2), Color.White);
        }
        if (sea + 640 > view.Top)
            Repeat(batch, beams.Value, view, sea, 1280, 640, turn + time / 120f, Color.White);
        Glints(batch, view, sea, view.Height, turn, time, true);

        if (sea + 8 < view.Top)
            return;
        int offset = (int)MathF.Round(Main.screenPosition.X);
        for (int worldX = (view.Left + offset) / 8 * 8; worldX < view.Right + offset; worldX += 8)
        {
            float phase = worldX % Period * (MathHelper.TwoPi / Period);
            float swell = MathF.Sin(phase * 21 + time * 1.8f) + 0.58f * MathF.Sin(phase * 49 - time * 2.6f);
            int crest = sea + (int)(swell * 2);
            int x = worldX - offset;
            Color light = HarborAurora.Light(worldX, time);
            light.A = 0;
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, crest - 1, 8, 7), Pixel, light * 0.26f);
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, crest, 8, 2), Pixel, light * (0.71f - swell * 0.16f));
        }
    }

    private static void Glints(SpriteBatch batch, Rectangle view, int top, int height, float shift, float time, bool underwater)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            return;
        for (int i = 0; i < 112; i++)
        {
            float u = Wrap(i * 0.75488f - shift);
            float v = i * 0.41421f;
            if (underwater)
                v += (top - view.Top) * 0.75f / height - time * (0.004f + i % 4 * 0.002f);
            int x = view.Left + (int)(u * view.Width);
            int y = (underwater ? view.Top : top) + (int)(Wrap(v) * height);
            if (y < top + 6 || y < view.Top)
                continue;
            float pulse = 0.5f + 0.5f * MathF.Sin(i + time * (0.68f + i % 7 * 0.16f));
            int r = (int)((7 + i % 6 * 3) * (0.55f + pulse * 0.45f));
            Color tint = i % 4 == 1 ? Pearl : Ice;
            batch.Draw(flare, new Rectangle(x - r, y - r, r * 2, r * 2), tint * (pulse * 0.83f));
        }
    }
}
