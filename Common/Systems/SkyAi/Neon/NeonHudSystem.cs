using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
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
    private static readonly Color Ink = new(15, 4, 35);
    private static readonly Color Cyan = new(32, 220, 236);
    private static readonly Color Pink = new(255, 77, 184);
    private static readonly Color Violet = new(166, 94, 255);

    internal static bool IsMaskingActive => Main.netMode != NetmodeID.Server && !Main.gameMenu &&
        SkyAiEncounterSystem.LocalSession is { Kind: SkyAiKind.Neon, Fighting: true } session &&
        SkyAiEncounterSystem.IsMember(Main.myPlayer, session.Kind, session.Id) && !Main.LocalPlayer.creativeGodMode &&
        !LucidSnapshotPlayer.IsEquippedAuthoritative(Main.LocalPlayer);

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
        Rect(0, 0, w, h, new Color(34, 19, 74) * 0.025f);
        for (int y = tick / 3 % 5; y < h; y += 5)
            Rect(0, y, w, 1, Ink * 0.045f);
        DrawEdges(w, h, tick);

        // Position masks in UI units, keeping the scanlines and RGB offsets pixel sharp.
        float scale = Main.UIScale;
        int width = (int)(w / scale), height = (int)(h / scale);
        bool inventory = Main.playerInventory;
        DrawRegion(0, 0, inventory ? 574 : 526, inventory ? 306 : 84, tick, scale);
        int map = Main.mapEnabled && Main.mapStyle == 1 ? (int)(240 * Main.MapScale) + 22 : 0;
        DrawRegion(width - 330, 0, 330, 94 + map, tick + 17, scale);
        // The vertical mana display extends below the hearts even with the minimap off.
        int manaStars = Math.Clamp((Main.LocalPlayer.statManaMax2 + 19) / 20, 1, 20);
        int manaBottom = Math.Min((int)MathF.Ceiling(h / scale), Math.Max(320, 30 + 28 * manaStars + 40));
        if (94 + map < manaBottom)
            DrawRegion(width - 52, 94 + map, 52, manaBottom - 94 - map, tick + 23, scale);
        if (!inventory)
        {
            int y = SkyAiArcadeSystem.ScoreY(width);
            int half = Math.Min(340, SkyAiArcadeSystem.ScoreWidthLimit(width, y) / 2 + 18);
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
        int left = (int)MathF.Floor(x * scale), top = (int)MathF.Floor(y * scale);
        int w = (int)MathF.Ceiling(width * scale) + 2, h = (int)MathF.Ceiling(height * scale) + 2;
        Rect(left, top, w, h, Ink * .98f);
        if (w < 20 || h < 16)
            return;

        // Large, slow tears behind smaller blocks so the bright pixels don't flash in unison.
        FastRandom bands = new(tick / 8);
        for (int row = 0; row < h; row += bands.Next(6, 15))
        {
            int length = bands.Next(w / 4, w);
            int px = left + bands.Next(w - length);
            int py = top + row;
            int thickness = Math.Min(h - row, bands.Next(5, 18));
            Color tint = bands.Next(3) switch { 0 => Cyan, 1 => Pink, _ => Violet };
            Rect(px, py, length, thickness, Color.Lerp(Ink, tint, .38f));
            Rect(px - 4, py, length / 2, 2, Cyan);
            Rect(px + length / 3 + 4, py + thickness - 1, length / 2, 2, Pink);
            Rect(px + length / 4, py + thickness / 2, length / 3, 2, Ink);
        }

        FastRandom noise = new(tick / 4);
        for (int i = 0; i < width * height / 225; i++)
        {
            int px = left + noise.Next(w - 18);
            int py = top + noise.Next(h - 7);
            int length = noise.Next(3, 19), thickness = noise.Next(2, 8);
            Color tint = noise.Next(10) switch
            {
                0 => Color.White,
                1 or 2 => Cyan,
                3 or 4 => Pink,
                5 or 6 => Violet,
                _ => Ink
            };
            Rect(px, py, length, thickness, tint);
            if ((i & 3) == 0)
            {
                Rect(px - 3, py, 3, thickness, Cyan);
                Rect(px + length, py + 1, 3, thickness, Pink);
            }
        }

        int age = tick % 64;
        if (age < 10)
        {
            int py = top + (h - 16) * age / 10;
            Rect(left, py, w, 16, Ink);
            Rect(left - 9, py, w, 4, Cyan);
            Rect(left + 12, py + 11, w, 5, Pink);
            Rect(left + w / 4, py + 5, w / 2, 4, Violet);
            Rect(left + w / 3, py + 4, w / 5, 2, Color.White);
        }
    }
}
