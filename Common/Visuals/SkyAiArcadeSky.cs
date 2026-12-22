using System;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Arcade;
using FracturedRefrain.Common.Systems.SkyAi.Neon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;

namespace FracturedRefrain.Common.Visuals;

internal sealed class SkyAiArcadeSky : CustomSky
{
    internal readonly record struct Palette(Color Horizon, Color Grid, Color Accent);
    internal static Palette Colors(SkyAiKind kind) => kind switch
    {
        SkyAiKind.Neon => new(new(65, 25, 108), new(185, 163, 255), new(255, 157, 218)),
        SkyAiKind.DeepSeek => new(new(12, 60, 105), new(81, 182, 255), new(109, 250, 189)),
        SkyAiKind.Claude => new(new(104, 46, 39), new(246, 135, 76), new(255, 218, 104)),
        _ => new(new(70, 38, 90), new(200, 185, 255), new(255, 139, 193))
    };

    internal bool Enabled { get; private set; }
    internal SkyAiKind Theme { get; set; }
    private float scroll, drive;
    public override void Activate(Vector2 position, params object[] args) => Enabled = true;
    public override void Deactivate(params object[] args) => Enabled = false;
    public override bool IsActive() => Enabled || Opacity > 0;
    public override void Reset()
    {
        Enabled = false;
        scroll = drive = Opacity = 0;
    }

    public override void Update(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server || !SkyAiArcadeSceneEffect.InRange(Main.LocalPlayer))
        {
            Reset();
            return;
        }

        Opacity = Math.Clamp(Opacity + (Enabled ? 0.028f : -0.022f), 0, 1);
        SkyAiSession s = SkyAiEncounterSystem.LocalSession;
        bool fighting = s is { Valid: true, Fighting: true };
        bool overdrive = fighting && SkyAiArcadeSystem.Phase(s) >= 2;
        drive = MathHelper.Lerp(drive, overdrive ? 1 : 0, 0.08f);
        scroll = (scroll + (fighting ? 0.022f + drive * 0.017f : 0.007f)) % 1;
    }

    internal static void Pixel(SpriteBatch batch, int x, int y, int w, int h, Color color) =>
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), new Rectangle(0, 0, 1, 1), color);

    public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
    {
        // Draw closer than the vault (depth 2), still entirely behind the playfield.
        if (Main.netMode == NetmodeID.Server || minDepth > 1 || maxDepth <= 1 || Opacity <= 0 ||
            !SkyAiArcadeSceneEffect.InRange(Main.LocalPlayer))
            return;
        int w = Main.screenWidth, h = Main.screenHeight, horizon = h * 61 / 100;
        if (w < 100 || h < 100)
            return;
        float time = Main.GlobalTimeWrappedHourly;
        float fade = MathHelper.SmoothStep(0, 1, Opacity);
        float beat = drive * (0.5f + 0.5f * MathF.Sin(time * 6));
        Palette p = Colors(Theme);
        Color dusk = Color.Lerp(p.Horizon, p.Accent, beat * 0.09f);
        Color midnight = new(7, 7, 27);
        for (int i = 0; i < 64; i++)
        {
            int top = i * h / 64, bottom = (i + 1) * h / 64;
            float d = top < horizon ? top / (float)horizon : (h - top) / (float)(h - horizon);
            Pixel(batch, 0, top, w, bottom - top, Color.Lerp(midnight, dusk, d * d) * fade);
        }

        // Deterministic sky coordinates keep visual randomness out of gameplay.
        for (int i = 0; i < 156; i++)
        {
            int layer = i % 3 + 1;
            int x = Wrap(i * 397 + (int)((time * 3 - Main.screenPosition.X * 0.055f) * layer), w);
            int y = Wrap(i * 173 - (int)(Main.screenPosition.Y * 0.035f * layer), horizon);
            Color tint = i % 2 == 0 ? p.Grid : p.Accent;
            if (i % 7 == 0)
            {
                Pixel(batch, x, y, 24 * layer, 6, tint * (0.032f * fade));
                Pixel(batch, x + 8, y - 6, 14 * layer, 6, tint * (0.024f * fade));
            }
            float pulse = 0.23f + 0.1f * MathF.Sin(time * 2 + i);
            Pixel(batch, x, y, layer, layer, Color.Lerp(tint, Color.White, 0.42f) * (fade * pulse));
        }

        for (int x = 0; x < w; x += 16)
        {
            int tower = 6 + (x / 16 * 37 % 13) * 4;
            Pixel(batch, x, horizon - tower, 15, tower, midnight * (0.28f * fade));
            float wave = MathF.Sin(time * 2.6f + x * 0.033f) + MathF.Sin(time * 4 + x * 0.09f);
            int level = 4 * (int)(7 + 3 * wave + beat * 3);
            Pixel(batch, x + 2, horizon - level, 10, level, p.Accent * (0.085f * fade));
            Pixel(batch, x + 2, horizon - level - 4, 10, 2, p.Accent * (0.19f * fade));
        }

        int depth = h - horizon;
        Color grid = Color.Lerp(p.Grid, p.Accent, beat * 0.26f);
        for (int i = -16; i <= 16; i++)
        {
            Point end = new(w / 2 + i * w / 14, h);
            Vector2 ray = end.ToVector2() - new Vector2(w / 2, horizon);
            // Omit the tightly packed first pixels at the vanishing point.
            Vector2 start = new(w / 2 + (int)(ray.X * 0.055f), horizon + (int)(depth * 0.055f));
            ShatteredFirmamentSky.Line(batch, start, end.ToVector2(), 1, grid * (0.13f * fade));
        }
        for (int i = 0; i < 13; i++)
        {
            float t = (i + scroll) / 13;
            int y = horizon + (int)(depth * t / (5 - 4 * t));
            Pixel(batch, 0, y, w, t > 0.8f ? 2 : 1, grid * ((0.055f + t * 0.14f) * fade));
        }
        Pixel(batch, 0, horizon, w, 2, p.Accent * (0.32f * fade));
        if (Theme != SkyAiKind.Neon && !NeonHudSystem.IsMaskingActive)
            for (int y = 1; y < h; y += 5)
                Pixel(batch, 0, y, w, 1, midnight * (0.07f * fade));
        for (int i = 0; i < 4; i++)
        {
            bool right = i % 2 == 1, bottom = i >= 2;
            int x = right ? w - 13 : 10, y = bottom ? h - 13 : 10;
            Pixel(batch, right ? x - 39 : x, y, 42, 3, p.Grid * (0.52f * fade));
            Pixel(batch, x, bottom ? y - 27 : y, 3, 30, p.Grid * (0.52f * fade));
            Pixel(batch, right ? x - 9 : x + 7, bottom ? y - 9 : y + 7, 5, 5, p.Accent * (0.68f * fade));
        }
    }

    private static int Wrap(int value, int length) => (value % length + length) % length;
}
