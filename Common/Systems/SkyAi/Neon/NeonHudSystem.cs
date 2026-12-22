using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Systems.SkyAi.Arcade;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.Utilities;

namespace FracturedRefrain.Common.Systems.SkyAi.Neon;

[Autoload(Side = ModSide.Client)]
public sealed class NeonHudSystem : ModSystem
{
    private static readonly Color Ink = new(24, 8, 52);
    private static readonly Color Cyan = new(32, 220, 236);
    private static readonly Color Pink = new(255, 77, 184);
    private static readonly Color Violet = new(166, 94, 255);

    internal static bool IsMaskingActive => Main.netMode != NetmodeID.Server && !Main.gameMenu &&
        SkyAiEncounterSystem.LocalSession is { Kind: SkyAiKind.Neon, Fighting: true } session &&
        SkyAiEncounterSystem.IsMember(Main.myPlayer, session.Kind, session.Id) && !Main.LocalPlayer.creativeGodMode;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!IsMaskingActive)
            return;

        bool menu = Main.ingameOptionsWindow || Main.inFancyUI || Main.InGameUI.CurrentState != null;
        if (!menu && !Main.drawingPlayerChat)
        {
            foreach (GameInterfaceLayer layer in layers)
                if (layer.Name is "Vanilla: Cursor" or "Vanilla: Smart Cursor Targets" or "Vanilla: Gamepad Lock On")
                    layer.Active = false;
        }

        // Options can stop the draw loop before vanilla draws the combat HUD.
        // Normally the last HUD layers sit just before chat, after the arcade score.
        string anchor = menu ? "Vanilla: Ingame Options" : "Vanilla: Player Chat";
        int index = layers.FindIndex(layer => layer.Name == anchor);
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: GeminiNeonOverlay",
                DrawOverlay, InterfaceScaleType.None));
    }

    private static void Rect(int x, int y, int w, int h, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h),
            new Rectangle(0, 0, 1, 1), color);

    private static bool DrawOverlay()
    {
        if (!IsMaskingActive)
            return true;

        int w = Main.screenWidth, h = Main.screenHeight;
        int tick = (int)(Main.GameUpdateCount % 3600000);
        Rect(0, 0, w, h, new Color(34, 19, 74) * 0.07f);
        for (int y = tick / 3 % 5; y < h; y += 5)
            Rect(0, y, w, 1, Ink * 0.08f);
        DrawEdges(w, h, tick);

        // Position masks in UI units, keeping the scanlines and RGB offsets pixel sharp.
        float scale = Main.UIScale;
        int width = (int)(w / scale), height = (int)(h / scale);
        bool inventory = Main.playerInventory;
        DrawRegion(0, 0, inventory ? 574 : 526, inventory ? 306 : 84, tick, scale);
        int map = Main.mapEnabled && Main.mapStyle == 1 ? (int)(240 * Main.MapScale) + 22 : 0;
        DrawRegion(width - 318, 0, 318, 94 + map, tick + 17, scale);
        if (!inventory)
        {
            int y = SkyAiArcadeSystem.ScoreY(width);
            int half = Math.Min(300, SkyAiArcadeSystem.ScoreWidthLimit(width, y) / 2 + 18);
            DrawRegion(width / 2 - half, y - 20, half * 2, 44, tick + 33, scale);
        }
        DrawRegion(width / 2 - 276, height - 88, 552, 76, tick + 49, scale);

        if (tick % 40 < 4)
        {
            FastRandom sweep = new(tick / 40);
            int count = sweep.Next(2, 4);
            for (int i = 0; i < count; i++)
            {
                int y = sweep.Next(h) + tick % 40 * 3;
                Rect(0, y, w, 1, Cyan * 0.19f);
                Rect(0, y + sweep.Next(1, 4), w, 1, Pink * 0.16f);
            }
        }
        return true;
    }

    private static void DrawEdges(int w, int h, int tick)
    {
        for (int side = 0; side < 4; side++)
        {
            int age = (tick + side * 34) % 136;
            if (age >= 58)
                continue;
            bool vertical = side % 2 != 0;
            int length = vertical ? h : w;
            int span = length / 3;
            int start = (length + span) * age / 58 - span;
            Color tint = side < 2 ? Cyan : Pink;
            for (int i = 0; i < 6; i++)
            {
                int depth = 1 + i * i;
                Color glow = tint * (0.24f / (i + 1));
                if (vertical)
                    Rect(side == 1 ? w - depth : 0, start, depth, span, glow);
                else
                    Rect(start, side == 2 ? h - depth : 0, span, depth, glow);
            }
        }
    }

    private static void DrawRegion(int x, int y, int width, int height, int tick, float scale)
    {
        int left = (int)(x * scale), top = (int)(y * scale);
        int w = (int)(width * scale), h = (int)(height * scale);
        Rect(left, top, w, h, Ink * 0.38f);

        // Broad slices hold for several ticks. Smaller specks jump independently.
        FastRandom bands = new(tick / 6);
        for (int i = 0; i < height / 9 + 3; i++)
        {
            int length = bands.Next(w / 10, w * 3 / 4);
            int px = left + bands.Next(w - length);
            int py = top + bands.Next(h - 8);
            int thickness = bands.Next(2, 9);
            Color tint = (i % 3) switch { 0 => Cyan, 1 => Pink, _ => Violet };
            Rect(px, py, length, thickness, (i % 4 == 0 ? Ink : tint) * 0.33f);
            Rect(px - 4, py, length, 1, Cyan * 0.52f);
            Rect(px + 5, py + thickness, length, 1, Pink * 0.48f);
        }

        FastRandom noise = new(tick / 2);
        for (int i = 0; i < width * height / 1300; i++)
        {
            int px = left + noise.Next(w - 16);
            int py = top + noise.Next(h - 4);
            Rect(px, py, noise.Next(2, 17), noise.Next(1, 5), (i % 2 == 0 ? Violet : Cyan) * 0.57f);
        }

        int age = tick % 64;
        if (age < 6)
        {
            int py = top + (h - 12) * age / 6;
            Rect(left, py, w, 12, Ink * 0.64f);
            Rect(left - 9, py, w, 3, Cyan * 0.72f);
            Rect(left + 12, py + 8, w, 3, Pink * 0.68f);
            Rect(left + w / 4, py + 4, w / 2, 2, Violet * 0.85f);
        }
    }
}
