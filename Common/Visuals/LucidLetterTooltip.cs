using System;
using System.Collections.ObjectModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;
using static FracturedRefrain.Common.Visuals.LucidLetterInk;

namespace FracturedRefrain.Common.Visuals;

/// <summary>One local tooltip pass. The front and back occupy the same space.</summary>
internal sealed class LucidLetterTooltip
{
    private const string Root = "Mods.FracturedRefrain.Common.LucidSnapshot.Letter.";
    private const float Width = 526, Height = 476, Left = 34, Right = Width - 26;
    private static readonly Color Blue = new(46, 69, 113);
    private static readonly Color Red = new(170, 60, 46);
    private static readonly Color Indigo = new(31, 30, 59);
    private static long _lastHover, _startHover, _turnTime;
    private static bool _wasBack;

    // Native chat tags, prefix colours and other mods' hooks stay on the backing sheet.
    private readonly int[] _nativeY;
    private readonly int _nativeX;
    private readonly float _scale, _nativeScale, _seconds;
    private readonly Vector2 _origin;

    internal static LucidLetterTooltip DrawLetter(ReadOnlyCollection<TooltipLine> lines,
        int x, int y, string name, string drag, string shutter)
    {
        if (Main.netMode == NetmodeID.Server || !Ready)
            return null;

        bool pad = PlayerInput.UsingGamepad;
        bool back = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift) ||
            (pad && GamePad.GetState(PlayerIndex.One).IsButtonDown(Buttons.LeftStick));
        var letter = new LucidLetterTooltip(lines, x, y, name, back);
        if (back)
            letter.Back(drag, shutter);
        else
            letter.Front(name, drag, shutter, pad);
        return letter;
    }

    private LucidLetterTooltip(ReadOnlyCollection<TooltipLine> lines, int x, int y, string name, bool back)
    {
        // Both faces share the signature clock, even while single-player updates are paused.
        long now = Environment.TickCount64;
        if (_lastHover == 0 || now - _lastHover > 200)
        {
            _startHover = now;
            _turnTime = now - 200;
        }
        else if (back != _wasBack)
            _turnTime = now;
        _wasBack = back;
        _lastHover = now;
        _seconds = (now - _startHover) / 1000f;
        float rise = 1 - MathHelper.SmoothStep(0, 1, _seconds / .18f);
        float turn = 1 - MathHelper.SmoothStep(0, 1, (now - _turnTime) / 160f);
        float curl = Math.Max(turn, 1 - MathHelper.SmoothStep(0, 1, _seconds / .29f));

        _nativeY = new int[lines.Count];
        int extras = 0;
        float extraWidth = 0, measuredWidth = 0, measuredHeight = 0;
        for (int i = 0; i < lines.Count; ++i)
        {
            TooltipLine line = lines[i];
            Vector2 size = ChatManager.GetStringSize(FontAssets.MouseText.Value, line.Text, Vector2.One);
            measuredWidth = Math.Max(measuredWidth, size.X);
            measuredHeight += size.Y;
            if (line.Mod == "Terraria" && ((line.Name == "ItemName" && line.Text == name) ||
                (line.Name.StartsWith("Tooltip", StringComparison.Ordinal) && int.TryParse(line.Name.AsSpan(7), out _))))
                continue;

            _nativeY[i] = 6 + extras;
            extras += (int)MathF.Ceiling(size.Y) + 2;
            extraWidth = Math.Max(extraWidth, size.X);
        }

        // MouseText_DrawItemTooltip has already drawn the optional box at (x-14, y-9)
        // with 28/13 px padding. Keep it covered throughout the pop and page turn.
        bool opaque = Main.SettingsEnabled_OpaqueBoxBehindTooltips;
        int extraHeight = extras == 0 ? 0 : extras + 14;
        float fit = Math.Min(1f, Math.Min((Main.screenWidth - 8) / Width,
            (Main.screenHeight - 8f) / (Height + extraHeight)));
        _scale = fit * (1 - .19f * rise - .065f * turn);
        int width = Math.Min(Main.screenWidth, (int)MathF.Ceiling(Math.Max(
            Width * _scale, opaque ? measuredWidth + 44 : 0)));
        _nativeScale = Math.Min(_scale, Math.Max(1, width - 32f) / Math.Max(1, extraWidth));
        int footer = (int)MathF.Ceiling(extraHeight * _nativeScale);
        int height = Math.Min(Main.screenHeight, (int)MathF.Ceiling(Math.Max(
            Height * _scale + footer, opaque ? measuredHeight + 29 : 0)));
        int left = Math.Clamp(x - 22, 0, Main.screenWidth - width);
        int top = Math.Clamp(y - 17, 0, Main.screenHeight - height);
        int paperHeight = height - footer;
        _origin = new Vector2(left + (width - Width * _scale) * .5f, top + (paperHeight - Height * _scale) * .5f);
        _nativeX = left + 16;
        for (int i = 0; i < _nativeY.Length; ++i)
            if (_nativeY[i] != 0)
                _nativeY[i] = top + paperHeight + (int)(_nativeY[i] * _nativeScale);

        // A native box clipped by the viewport can reach into the stepped corners.
        if (opaque)
        {
            int maskX = Math.Max(0, x - 14);
            int maskY = Math.Max(0, y - 9);
            int maskWidth = Math.Min(Main.screenWidth, x + (int)measuredWidth + 14) - maskX;
            int maskHeight = Math.Min(Main.screenHeight, y + (int)measuredHeight + 4) - maskY;
            if (maskWidth > 0 && maskHeight > 0)
                Fill(Main.spriteBatch, new Rectangle(maskX, maskY, maskWidth, maskHeight), Indigo);
        }
        Paper(left, top, width, paperHeight, height, curl, back);
    }

    internal bool DrawNativeLine(DrawableTooltipLine line)
    {
        if ((uint)line.Index >= (uint)_nativeY.Length)
            return true;
        if (_nativeY[line.Index] == 0)
            return false;
        line.X = _nativeX;
        line.Y = _nativeY[line.Index];
        line.BaseScale *= _nativeScale;
        return true;
    }

    private void Paper(int left, int top, int width, int paperHeight, int height, float curl, bool back)
    {
        // The lower indigo sheet stays visible under the two-step paper edge.
        int px = Math.Max(1, (int)MathF.Round(3 * _scale));
        void Block(int x, int y, int w, int h, Color color) =>
            Fill(Main.spriteBatch, new Rectangle(left + x, top + y, w, h), color);
        void Sheet(int x, int y, int w, int h, Color color)
        {
            Block(x + 2 * px, y, w - 4 * px, px, color);
            Block(x + px, y + px, w - 2 * px, px, color);
            Block(x, y + 2 * px, w, h - 4 * px, color);
            Block(x + px, y + h - 2 * px, w - 2 * px, px, color);
            Block(x + 2 * px, y + h - px, w - 4 * px, px, color);
        }

        Sheet(px, px, width - px, height - px, Indigo * .52f);
        Sheet(0, 0, width - px, height - px, Indigo);
        Sheet(px, px, width - 3 * px, height - 3 * px, new Color(56, 60, 102));
        Sheet(2 * px, 2 * px, width - 5 * px, paperHeight - 5 * px, new Color(190, 142, 87));
        Sheet(px, px, width - 5 * px, paperHeight - 6 * px, new Color(255, 240, 199));
        Sheet(2 * px, 2 * px, width - 6 * px, paperHeight - 7 * px, new Color(246, 228, 189));

        int inner = width - 6 * px;
        Block(width - 6 * px, 4 * px, 2 * px, paperHeight - 11 * px, new Color(161, 110, 65) * .08f);
        for (int y = back ? 93 : 117; y <= (back ? 429 : 357); y += 24)
            Block(2 * px, (int)(_origin.Y - top + y * _scale), inner, 1, Blue * .12f);
        Crease(back ? 165 : 178);
        Crease(back ? 357 : 362);
        void Crease(int crease)
        {
            int y = (int)(_origin.Y - top + crease * _scale);
            Block(2 * px, y - 2 * px, inner, 2 * px, new Color(120, 78, 55) * .06f);
            Block(2 * px, y - px, inner, px, new Color(120, 78, 55) * .11f);
            Block(2 * px, y, inner, px, Color.White * .48f);
        }

        // The lifted corner uncovers the darker sheet, then drops back into a small dog-ear.
        int steps = Math.Clamp((int)((18 + 21 * curl) * _scale / px), 3, 13);
        int start = width - (steps + 4) * px;
        Block(start - px, px * 2, (steps + 1) * px, steps * px, new Color(141, 87, 51) * .24f);
        for (int i = 0; i < steps; ++i)
        {
            int y = (i + 1) * px;
            if (i > 0)
                Block(start, y, i * px, px, new Color(230, 188, 120));
            Block(start + i * px, y, px, px, new Color(255, 245, 205));
            Block(start + (i + 1) * px, y, (steps - i) * px, px, Indigo);
        }
    }

    private static string Text(string key) => Language.GetTextValue(Root + key);
    private static string Bound(string key, string binding) => Language.GetTextValue(Root + key, binding);

    // Fit each line to its allocated column, including unusually long key names.
    private void Write(string text, float y, float size = 20, float x = Left, float end = Right,
        bool accent = false, Motion motion = Motion.Still)
    {
        float width = Measure(text, size);
        float fitted = width > end - x ? size * (end - x) / width : size;
        var point = new Vector2(x, y + (size - fitted) / 2);
        Draw(Main.spriteBatch, text, _origin + point * _scale, fitted * _scale, accent ? Red : Blue, (int)y, _seconds, motion);
    }

    private void Front(string name, string drag, string shutter, bool pad)
    {
        string edition = Text("Edition");
        float stamp = Right - 28 - Math.Min(218, Measure(edition, 16));
        bool wideName = Measure(name, 35) > stamp - Left - 12;
        Write(name, 17, 35, end: wideName ? Right - 28 : stamp - 12, motion: Motion.Title);
        Write(edition, wideName ? 60 : 28, 16, stamp, Right - 28, accent: true);
        Write(Text("Subtitle"), 59, 17, end: wideName ? stamp - 12 : Right);
        Write(Text("Motto"), 83, 21, accent: true, motion: Motion.Accent);
        Write(Text("Granted"), 119);
        string clause = Text("Clause");
        string everything = Text("Everything");
        float accentX = Math.Min(Left + Measure(clause, 20) + 4, Right - Measure(everything, 20));
        Write(clause, 143, end: accentX - 4);
        Write(everything, 143, x: accentX, accent: true, motion: Motion.Accent);
        Underline(Main.spriteBatch, _origin + new Vector2(accentX, 164) * _scale,
            Measure(everything, 20) * _scale, _scale, Red, _seconds);

        Action("Drag", Bound("DragAction", drag), 191, "DragNote");
        Action("Photo", Bound("PhotoAction", shutter), 239, "PhotoNote");
        Action("Page", Bound("PageAction", shutter), 287, "PageNote");
        Action("Retake", Text("RetakeAction"), 335, null);

        // Leave the entire crossing arc of the outer signature letters clear.
        Write(Text("Owner"), 370, 19, motion: Motion.Aside);
        Write(Text("Answer"), 394, 21, Left + 16, Right - 202, motion: Motion.Aside);
        Write(Text(pad ? "PadFlip" : "Flip"), 435, 15, end: Right - 202, accent: true);
        Signature(Main.spriteBatch, _origin + new Vector2(Right - 99, 428) * _scale, 31 * _scale, Blue, _seconds);
    }

    private void Action(string title, string action, float y, string note)
    {
        string label = Text(title);
        float x = Left + Measure(label, 20) + 8;
        Write(label, y, accent: true, motion: Motion.Accent);
        Write(action, y, x: x);
        if (note != null)
            Write(Text(note), y + 24, 19, x + 8, motion: Motion.Aside);
    }

    private void Back(string drag, string shutter)
    {
        Write(Text("Back"), 19, 30, end: Right - 28, motion: Motion.Title);
        Write(Text("Barnaby"), 59, 19, motion: Motion.Aside);
        Detail(Text("Wear"), "WearA", "WearB", 95);
        Detail(Bound("Hold", drag), "HoldA", "HoldB", 167);
        Detail(Bound("Tap", shutter), "TapA", "TapB", 239);
        Detail(Bound("Tear", shutter), "TearA", "TearB", 311);
        Detail(Text("Passive"), "PassiveA", null, 383);
        Write(Text("PS"), 437, 17, motion: Motion.Aside);
    }

    private void Detail(string title, string first, string second, float y)
    {
        // The binding remains still even when the skill name moves.
        int split = title.IndexOf("  ", StringComparison.Ordinal);
        if (split >= 0)
        {
            string action = title[..(split + 2)];
            string skill = title[(split + 2)..];
            float x = Math.Min(Left + Measure(action, 19), Right - Measure(skill, 19));
            Write(action, y, 19, end: x, accent: true);
            Write(skill, y, 19, x, accent: true, motion: Motion.Accent);
        }
        else
            Write(title, y, 19, accent: true, motion: Motion.Accent);
        Write(Text(first), y + 24, 18);
        if (second != null)
            Write(Text(second), y + 48, 18);
    }
}
