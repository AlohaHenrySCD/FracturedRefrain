using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.ResourceSets;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.DeepSeek;

public sealed class DeepSeekLifeOverlay : ModResourceOverlay
{
    public override bool IsLoadingEnabled(Mod mod) => SkyAiWorldSystem.ChallengeEnabled(SkyAiKind.DeepSeek);

    private static bool Visible => SkyAiDeepSeekPlayer.Current is { Active: true };

    public override bool PreDrawResourceDisplay(PlayerStatsSnapshot snapshot, IPlayerResourcesDisplaySet displaySet,
        bool drawingLife, ref Color textColor, out bool drawText)
    {
        drawText = !drawingLife || !Visible;
        return drawText;
    }

    public override bool DisplayHoverText(PlayerStatsSnapshot snapshot, IPlayerResourcesDisplaySet displaySet,
        bool drawingLife) => !drawingLife || !Visible;

    // Horizontal bars draw text before PreDrawResourceDisplay. Fancy and horizontal bars can
    // retain a hover flag from the last frame on which vanilla hearts were drawn.
    internal static void Install()
    {
        On_HorizontalBarsPlayerResourcesDisplaySet.DrawLifeBarText += LifeText;
        On_CommonResourceBarMethods.DrawLifeMouseOver += LifeHover;
    }

    internal static void Remove()
    {
        On_HorizontalBarsPlayerResourcesDisplaySet.DrawLifeBarText -= LifeText;
        On_CommonResourceBarMethods.DrawLifeMouseOver -= LifeHover;
    }

    private static void LifeText(On_HorizontalBarsPlayerResourcesDisplaySet.orig_DrawLifeBarText orig,
        SpriteBatch batch, Vector2 anchor)
    {
        if (!Visible)
            orig(batch, anchor);
    }

    private static void LifeHover(On_CommonResourceBarMethods.orig_DrawLifeMouseOver orig)
    {
        if (!Visible)
            orig();
    }

    internal static bool Draw()
    {
        if (!Visible)
            return true;

        Player p = Main.LocalPlayer;
        int value = p.statLife <= 1 ? 0 : p.statLife;
        int max = Math.Max(1, p.statLifeMax2);
        float fill = Math.Clamp(value / (float)max, 0f, 1f);
        float danger = MathHelper.SmoothStep(0f, 1f, Math.Clamp((fill - 0.72f) / 0.24f, 0f, 1f));
        float pulse = 0.65f + 0.35f * MathF.Sin(Main.GlobalTimeWrappedHourly * (8 + 12 * danger));
        Color cyan = new(64, 214, 255);
        Color accent = Color.Lerp(cyan, new Color(255, 47, 76), danger * pulse);
        Color foam = Color.Lerp(new Color(210, 248, 255), new Color(255, 176, 166), danger);
        const int width = 208, y = 15;
        int x = Main.screenWidth - 276;
        int length = (int)MathF.Round(width * fill);
        SpriteBatch batch = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        void Bar(int left, int top, int w, int h, Color color)
        {
            if (w > 0)
                batch.Draw(pixel, new Rectangle(left, top, w, h), new Rectangle(0, 0, 1, 1), color);
        }

        Bar(x - 23, y - 5, width + 30, 28, accent * (0.12f + danger * pulse * 0.5f));
        Bar(x - 21, y - 3, width + 26, 24, new Color(16, 29, 66));
        Bar(x - 2, y, width + 4, 18, accent);
        Bar(x, y + 2, width, 14, new Color(19, 48, 83));
        Bar(x, y + 2, length, 14, accent * 0.78f);
        Bar(x, y + 3, length, 2, foam);
        if (length > 0)
            Bar(x + length - 1, y + 2, 2, 14, Color.White);
        for (int i = 1; i < 8; i++)
            Bar(x + width * i / 8, y + 11, 2, 5, new Color(16, 29, 66) * 0.65f);

        Color cross = Color.Lerp(new Color(99, 242, 164), Color.Red, danger * pulse);
        Bar(x - 18, y + 7, 12, 4, cross);
        Bar(x - 14, y + 3, 4, 12, cross);
        Utils.DrawBorderString(batch, $"{value} / {max}", new Vector2(x + width / 2, y + 8),
            Color.White, 0.85f, 0.5f, 0.5f);
        return true;
    }
}
