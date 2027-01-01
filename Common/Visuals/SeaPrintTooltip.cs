using System;
using System.Collections.ObjectModel;
using Terraria.Localization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace FracturedRefrain.Common.Visuals;

// A single print, with the native price, prefix and mod lines kept below it.
internal sealed class SeaPrintTooltip
{
    private const int Width = 436, Height = 336;
    private static readonly Color Ink = new(39, 53, 79);
    private static long start, last;
    private readonly int[] nativeY;
    private readonly int nativeX;
    private readonly float nativeScale;

    internal SeaPrintTooltip(ReadOnlyCollection<TooltipLine> lines, int x, int y, string title)
    {
        long now = Environment.TickCount64;
        if (now - last > 400 || last == 0) start = now;
        last = now;
        float seconds = (now - start) / 1000f;
        var font = FontAssets.MouseText.Value;
        var batch = Main.spriteBatch;
        nativeY = new int[lines.Count];
        int extra = 0;
        float longest = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Mod == "Terraria" && (line.Name == "ItemName" && line.Text == title ||
                line.Name is "Tooltip0" or "Tooltip1" or "Tooltip2" or "Equipable")) continue;
            var size = ChatManager.GetStringSize(font, line.Text, Vector2.One);
            nativeY[i] = extra + 5;
            extra += (int)Math.Ceiling(size.Y) + 2;
            longest = Math.Max(longest, size.X);
        }

        float scale = Math.Min(1, Math.Min((Main.screenWidth - 8f) / Width,
            (Main.screenHeight - 18f) / (Height + extra)));
        nativeScale = scale * Math.Min(1, (Width - 28) / Math.Max(1, longest));
        int width = (int)(Width * scale);
        int left = Math.Clamp(x - 14, 0, Main.screenWidth - width);
        int bottom = (int)((Height + extra + 10) * scale);
        int top = Math.Clamp(y - 9, 0, Math.Max(0, Main.screenHeight - bottom));
        nativeX = left + (int)(13 * scale);
        for (int i = 0; i < lines.Count; i++)
            if (nativeY[i] != 0)
                nativeY[i] = top + (int)((Height + nativeY[i]) * scale);

        Vector2 Pos(float px, float py) => new(left + px * scale, top + py * scale);
        void Block(float px, float py, float w, float h, Color tint)
        {
            if (w <= 0) return;
            batch.Draw(TextureAssets.MagicPixel.Value, Pos(px, py), new Rectangle(0, 0, 1, 1),
                tint, 0, Vector2.Zero, new Vector2(w, h) * scale, SpriteEffects.None, 0);
        }
        void Label(string text, float px, float py, float size, int room, Color color)
        {
            float factor = Math.Min(size, room / Math.Max(1f, font.MeasureString(text).X));
            batch.DrawString(font, text, Pos(px, py), color, 0,
                Vector2.Zero, factor * scale, SpriteEffects.None, 0);
        }
        Block(3, 4, Width, Height, Color.Black * .36f);
        if (extra > 0) Block(0, Height - 1, Width, extra + 11, new Color(29, 39, 65));
        Block(0, 0, Width, Height, new Color(199, 187, 167));
        Block(0, 0, Width - 1, Height - 2, new Color(250, 245, 230));
        Block(11, 11, 414, 230, new Color(184, 178, 168));
        var sea = ModContent.Request<Texture2D>("FracturedRefrain/Assets/Backgrounds/SeaStation/SeaPrint",
            AssetRequestMode.ImmediateLoad).Value;
        // Keep the horizon steady and give the paper a small amount of look-around.
        int margin = sea.Width / 60;
        int offset = (int)(margin * Math.Clamp(Main.mouseX / (float)Main.screenWidth, 0, 1) * 2);
        var crop = new Rectangle(offset, 0, sea.Width - 2 * margin, sea.Height);
        batch.Draw(sea, Pos(12, 12), crop, Color.White, 0, Vector2.Zero,
            new Vector2(412f / crop.Width, 228f / crop.Height) * scale, SpriteEffects.None, 0);
        // Tiny amber highlights below the station window.
        for (int i = 0; i < 5; i++)
        {
            float phase = seconds * 2.4f + i * 2.1f;
            float lamp = 12 + 412 * (.771f * sea.Width - offset) / crop.Width;
            Block(lamp - 3 + MathF.Sin(phase) * 3, 184 + i * 5, 5 + 3 * MathF.Cos(phase), 1,
                new Color(255, 233, 169) * (.38f + .29f * MathF.Cos(phase)));
        }
        Label(title, 17, 252, 1.18f, 252, Ink);
        Label(Language.GetTextValue("Mods.FracturedRefrain.Items.LucidSnapshotCase.Tooltip"),
            17, 292, .93f, 253, new Color(104, 62, 58));
        if (LucidLetterInk.Ready)
            LucidLetterInk.Signature(batch, Pos(347, 288), 26 * scale, Ink, seconds);
    }

    internal bool NativeLine(DrawableTooltipLine line)
    {
        if ((uint)line.Index >= nativeY.Length) return true;
        if (nativeY[line.Index] == 0) return false;
        line.X = nativeX;
        line.Y = nativeY[line.Index];
        line.BaseScale *= nativeScale;
        return true;
    }
}
