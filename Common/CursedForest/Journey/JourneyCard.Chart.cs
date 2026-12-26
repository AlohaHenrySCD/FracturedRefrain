using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;

namespace FracturedRefrain.Common.CursedForest;

// The reverse of the passage ticket. The road runs right to left, as in the
// world. The pins use positions the game already transmits for co-op.
public sealed partial class JourneyCard
{
    private const int ChartLife = 480;
    private static Asset<Texture2D> route, pins;
    private static int chartTicks;
    private static string direction, upper, lower;

    internal static void Unfold(bool toggle = false)
    {
        if (Main.dedServ || !ForestStory.Exploring || Main.LocalPlayer.dead)
            return;
        if (toggle && chartTicks > 0 && OverReturnButton())
            return;
        chartTicks = toggle && chartTicks > 0 ? 0 : ChartLife;
        confirming = false;
        leftDown = true;
        direction = null;
        remaining = 0;
    }

    private static string Area(Player player)
    {
        Vector2 p = player.Center / 16;
        if (p.X is >= 607 and < 895 && p.Y < 382)
            return p.X < 729 ? "Loom" : "Wind";
        return p.X switch
        {
            < 170 => "Play",
            < 410 => "Village",
            < 555 => "Vigil",
            < 663 => "Hollow",
            < 763 => "Garden",
            < 893 => "Heart",
            < 1035 => "Stag",
            < 1170 => "Ferry",
            < 1232 => "Eye",
            _ => "Shore"
        };
    }

    // A second line preserves reading size for long English and Chinese hints.
    private static void SetDirection(string text)
    {
        direction = text;
        upper = text.Replace('\n', ' ');
        lower = null;
        if (FontAssets.MouseText.Value.MeasureString(upper).X <= 751)
            return;
        int cut = upper.Length / 2;
        for (int d = 0; d <= upper.Length / 5; d++)
        {
            const string breaks = " ，。！、？";
            if (breaks.Contains(upper[cut - d]))
            {
                cut -= d;
                break;
            }
            if (breaks.Contains(upper[cut + d]))
            {
                cut += d;
                break;
            }
        }
        while (cut + 1 < upper.Length && "」』”’）".Contains(upper[cut + 1]))
            cut++;
        lower = upper[(cut + 1)..].TrimStart();
        upper = upper[..(cut + 1)].TrimEnd();
    }

    private static Vector2 ChartPosition(Player player)
    {
        Vector2 tile = player.Center / 16;
        float x = Math.Clamp(.52f * tile.X, 52, 764);
        float y = tile.X is >= 569 and <= 894
            ? MathHelper.Lerp(77, 128, Math.Clamp((tile.Y - 320) / 120, 0, 1)) : 128;
        if (tile.X is >= 1170 and <= 1230 && tile.Y > 450)
            y = 148;
        return new Vector2(x, y);
    }

    private static (float scale, float fade, Vector2 origin) ChartLayout(int width, int height)
    {
        float fade = Math.Min(1, Math.Min(chartTicks / 22f, (ChartLife - chartTicks) / 9f));
        float scale = Math.Min(1, Math.Min((width - 26f) / 816, height / 710f));
        float top = Math.Min(84, height * .47f - scale * 252);
        var origin = new Vector2(MathF.Round(width / 2f - 408 * scale),
            MathF.Round(top - 8 * (1 - fade)));
        return (scale, fade, origin);
    }

    private static void Chart()
    {
        Player local = Main.LocalPlayer;
        var (scale, fade, origin) = ChartLayout(Main.screenWidth, Main.screenHeight);
        var batch = Main.spriteBatch;
        batch.Draw(route.Value, origin, null, Color.White * fade, 0, Vector2.Zero, scale, 0, 0);

        void Pin(int kind, float x, float y, float size)
        {
            batch.Draw(pins.Value, origin + new Vector2(x, y) * scale, pins.Value.Frame(4, 1, kind),
                Color.White * fade, 0, new Vector2(17, 18), scale * size, SpriteEffects.None, 0);
        }
        void Label(string text, int x, int y, int room, Color color, float size = 1)
        {
            float width = Math.Max(1, FontAssets.MouseText.Value.MeasureString(text).X);
            Utils.DrawBorderString(batch, text, origin + new Vector2(x, y) * scale, color * fade,
                Math.Min(size, room / width) * scale, .5f, .5f);
        }
        static string Loc(string name) => Language.GetTextValue(ForestWorld.Key + "Chart." + name);
        void Button(Rectangle rect, string key, Color ink)
        {
            Rectangle target = ButtonAt(rect, origin, scale);
            bool hover = target.Contains(Main.mouseX, Main.mouseY);
            if (hover)
                local.mouseInterface = true;
            var pixel = TextureAssets.MagicPixel.Value;
            batch.Draw(pixel, target, ink * (fade * (hover ? 1 : .67f)));
            target.Inflate(-2, -2);
            batch.Draw(pixel, target, (hover ? new Color(65, 50, 65) : new Color(23, 35, 59)) * fade);
            Label(Loc(key), rect.Center.X, rect.Center.Y, rect.Width - 14, hover ? Color.White : ink, .9f);
        }
        Label(Loc(Area(local)), 155, 35, 171, new Color(255, 221, 159), 1.06f);
        Button(ReturnTab, confirming ? "Stay" : "Return", new Color(255, 213, 132));
        Pin(0, 493, 36, .74f);
        Label(Loc("Me"), 529, 36, 46, Color.White, .91f);
        Pin(1, 568, 36, .74f);
        Label(Loc("Party"), 614, 36, 59, Color.White, .91f);
        byte bells = ForestChimes.Ringing;
        int count = (bells & 1) + ((bells >> 1) & 1) + ((bells >> 2) & 1);
        Label(Loc("Bells") + " " + count + "/3", 691, 36, 84, Color.Wheat, .89f);

        void Stamp(bool done, int x, int y)
        {
            if (done)
                Pin(2, x, y, .78f);
        }
        Stamp(ForestJourney.Reached(ForestBeat.Ferry), 577, 157);
        Stamp(ForestJourney.Reached(ForestBeat.Stag), 488, 157);
        Stamp(ForestWorld.Resolved, 410, 157);
        Stamp(ForestJourney.Reached(ForestBeat.Crown), 447, 51);
        Stamp(ForestGarden.Done, 377, 157);
        Stamp(ForestVigil.Finished, 257, 157);
        Vector2 here = ChartPosition(local);
        foreach (Player p in Main.ActivePlayers)
        {
            if (!ForestWorld.Online(p))
                continue;
            bool me = p.whoAmI == local.whoAmI;
            Vector2 point = me ? here : ChartPosition(p);
            float x = point.X, y = point.Y;
            // Preserve elevation in the lift. For a close pair slide the party
            // pin sideways by only the distance needed to see both diamonds.
            if (me)
                y += 2 * MathF.Sin(Main.GlobalTimeWrappedHourly * 4);
            else if (Math.Abs(y - here.Y) < 30 && Math.Abs(x - here.X) < 24)
            {
                bool left = here.X > 742 || here.X >= 74 && x < here.X;
                x = here.X + (left ? -24 : 24);
            }
            Pin(me ? 0 : 1, x, y, me ? 1 : .9f);
            if (ForestWorld.Marked(p))
                ForestInk.Line(batch, origin + new Vector2(x - 5, y + 14) * scale,
                    origin + new Vector2(x + 5, y + 14) * scale, 3 * scale, new Color(231, 132, 255) * fade);
        }
        if (confirming)
        {
            Label(Loc(ForestWorld.Resolved ? "Settled" : "Reset"), 336, 205, 560, Color.FloralWhite, .94f);
            Button(Depart, "Depart", new Color(255, 166, 112));
            return;
        }
        if (direction == null || chartTicks % 12 == 0)
        {
            string hint = ForestJourney.Hint(local);
            if (direction != hint)
                SetDirection(hint);
        }
        Label(upper, 408, lower == null ? 205 : 192, 720, Color.FloralWhite, .95f);
        if (lower != null)
            Label(lower, 408, 216, 720, Color.FloralWhite, .95f);
    }
}
