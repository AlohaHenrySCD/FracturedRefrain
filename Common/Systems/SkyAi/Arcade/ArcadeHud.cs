using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;

namespace FracturedRefrain.Common.Systems.SkyAi.Arcade;

public sealed partial class SkyAiArcadeSystem
{
    private readonly List<(Vector2 Point, float Angle, int Start)> sparks = new();
    private static readonly Color Ink = new(12, 10, 32);

    private static void Rect(int x, int y, int w, int h, Color color) =>
        SkyAiArcadeSky.Pixel(Main.spriteBatch, x, y, w, h, color);

    private static void Label(string text, int x, int y, Color color, float scale = 1, float opacity = 1)
    {
        var font = FontAssets.MouseText.Value;
        Vector2 origin = font.MeasureString(text) / 2;
        Utils.DrawBorderStringFourWay(Main.spriteBatch, font, text, x, y, color * opacity,
            Ink * opacity, origin, scale);
    }

    private bool DrawWorld()
    {
        Player player = Main.LocalPlayer;
        if (!SkyAiArcadeSceneEffect.InRange(player) || player.dead)
            return true;
        foreach (var spark in sparks)
        {
            int age = elapsed - spark.Start;
            for (int i = -1; i <= 1; i++)
            {
                Vector2 ray = (spark.Angle + i * 0.82f).ToRotationVector2();
                Vector2 at = spark.Point - Main.screenPosition + ray * (age * 2 + 2);
                Rect((int)at.X, (int)at.Y, 3, 3, (i == 0 ? Color.White : Color.Gold) * (1 - age / 12f));
            }
        }
        if (!SkyAiWorldSystem.ChallengesOpen || current != null ||
            !SkyAiArcadeSceneEffect.Nearby(player, out SkyAiKind k, out Point c) || SkyAiEncounterSystem.Get(k) is { Valid: true })
            return true;

        Vector2 core = SkyAiLayout.World(c, 0, 38);
        float dist = player.DistanceSQ(core);
        if (dist > 480 * 480 || !SkyAiWorldSystem.IntactCore(k, c))
            return true;
        bool clear = SkyAiWorldSystem.IsDowned(k);
        float pulse = MathF.Sin(Main.GlobalTimeWrappedHourly * 4);
        Vector2 atCore = core - Main.screenPosition;
        string prompt = Text(clear ? "Replay" : dist <= 128 * 128 ? "Start" : "InsertCoin");
        if (k == SkyAiKind.Neon)
            prompt = Text("GeminiCabinet", prompt);
        Label(prompt,
            (int)atCore.X, (int)(atCore.Y - 58 + 3 * pulse), clear ? Color.Gold : SkyAiArcadeSky.Colors(k).Grid,
            0.94f, 0.8f + pulse * 0.2f);
        return true;
    }

    // Leave room for the hotbar and the life display, including DeepSeek's replacement.
    internal static int ScoreY(int width) => width >= 1520 ? 30 : 106;

    internal static int ScoreWidthLimit(int width, int y)
    {
        int available = width - 36;
        if (y < 90)
            return available - 1040;
        return Main.mapStyle == 1 ? Math.Max(300, available - 500) : available;
    }

    private bool DrawHud()
    {
        if (Main.playerInventory || Main.mapFullscreen || Main.ingameOptionsWindow || Main.inFancyUI ||
            Main.InGameUI.CurrentState != null || PlayerInput.CurrentlyRebinding || Main.setKey != -1)
            return true;
        int w = Main.screenWidth, h = Main.screenHeight, cx = w / 2;
        SkyAiArcadeSky.Palette palette = SkyAiArcadeSky.Colors(kind);
        int y = ScoreY(w);
        if (kind == SkyAiKind.Neon && (ready > 0 || result > 0))
            Label(Text("Stage", bossName.ToUpperInvariant()), cx, y + 6, palette.Grid, 0.9f,
                result > 0 ? Math.Min(1, result / 30f) : 1);
        if (result > 0)
        {
            int age = ResultFrames - result;
            float alpha = Math.Min(1, result / 30f);
            if (cleared)
                for (int i = 0; i < 52; i++)
                {
                    int x = cx - 250 + (i * 139 + age * (i % 5 + 1)) % 500;
                    int fall = age * (2 + i % 3) - i * 7 % 100;
                    if (fall >= 0 && fall < 150)
                        Rect(x, y + fall, 3, 6, (i % 2 == 0 ? palette.Grid : palette.Accent) * (0.8f * alpha));
                }
            Label(Text(cleared ? "Clear" : "Over"), cx, y + 42, cleared ? Color.Gold : Color.Salmon, 1.6f, alpha);
            DrawScore(cx, y + 79, palette.Grid, alpha);
            return true;
        }

        if (current == null)
            return true;
        if (ready > 0)
        {
            Label(Text("Ready"), cx, y + 38, palette.Grid, 1.2f);
            Label(ready.ToString(), cx, y + 79, palette.Accent, 1.9f);
        }
        if (elapsed == 0)
            return true;

        DrawScore(cx, y, flash > 0 ? Color.Gold : palette.Grid, 1);
        if (flash > 0)
            Label(Text("Bonus"), cx, y + 26, Color.Gold, 0.82f, Math.Min(1, flash / 8f));
        if (cue > 0)
        {
            float alpha = Math.Min(1, cue / 16f);
            if (phase == 1)
            {
                Warning(cx, 0, palette.Accent, alpha);
                Warning(cx, h - 13, palette.Accent, alpha);
                Label(Text("Fight"), cx, y + 55, palette.Accent, 1.55f, alpha);
            }
            else
            {
                int slide = Math.Max(0, cue - 38) - Math.Max(0, 12 - cue);
                Color tint = cue % 14 < 7 ? palette.Accent : Color.White;
                Label(Text("Drive", phase), cx + slide * 6, y + 55, tint, 1.12f, alpha);
            }
        }
        return true;
    }

    private void DrawScore(int cx, int y, Color edge, float opacity)
    {
        string row = Text("Score", Score.ToString("D6"), Time, grazes.ToString("D2"), best.ToString("D6"));
        float width = Math.Max(1, FontAssets.MouseText.Value.MeasureString(row).X);
        float scale = Math.Min(0.86f, ScoreWidthLimit(Main.screenWidth, y) / width);
        int half = (int)(width * scale / 2) + 12;
        Rect(cx - half, y - 12, half * 2, 24, Ink * (0.78f * opacity));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Rect(cx - half, y + sign * 12, half * 2, 1, edge * (0.72f * opacity));
            Rect(cx + sign * half, y - 12, 2, 25, edge * opacity);
        }
        Label(row, cx, y, Color.White, scale, opacity);
    }

    private static void Warning(int cx, int y, Color tint, float opacity)
    {
        int half = Math.Min(cx - 8, 264);
        Rect(cx - half, y, 2 * half, 13, Ink * (0.65f * opacity));
        for (int i = 108; i < half - 10; i += 12)
            for (int j = 0; j < 4; j++)
            {
                Rect(cx + i + 6 - j * 2, y + j * 3, 5, 3, tint * (0.8f * opacity));
                Rect(cx - i - j * 2, y + j * 3, 5, 3, tint * (0.8f * opacity));
            }
        Label(Text("Warning"), cx, y + 6, tint, 0.70f, opacity);
    }
}
