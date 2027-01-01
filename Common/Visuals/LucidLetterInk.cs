using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

/// <summary>Local bitmap lettering. No system fonts, glyph rasterization or SpriteBatch changes at runtime.</summary>
[Autoload(Side = ModSide.Client)]
public sealed class LucidLetterInk : ModSystem
{
    private const string Folder = "Assets/UI/LucidLetter/";
    private const int Cell = 48, Columns = 32, Variants = 3, Em = 36;
    private const int Letters = 7, SignatureCell = 128;
    private static Asset<Texture2D> _atlas;
    private static readonly Dictionary<char, (int Slot, int Advance)> Glyphs = new();
    private static readonly (Rectangle Source, Vector2 Offset)[] Script = new (Rectangle, Vector2)[Letters * 2];

    internal static bool Ready => Main.netMode != NetmodeID.Server && _atlas?.IsLoaded == true;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        // The first character is a space. Each character owns three adjacent cells.
        using var map = new StringReader(Encoding.UTF8.GetString(Mod.GetFileBytes(Folder + "InkMap.txt")));
        string chars = map.ReadLine();
        string[] widths = map.ReadLine().Split(' ');
        for (int i = 0; i < chars.Length; i++)
            Glyphs.Add(chars[i], (i * Variants, int.Parse(widths[i], CultureInfo.InvariantCulture)));

        // The last two rows hold the pre-shaped signature and its reverse, relative to their centers.
        int top = (chars.Length * Variants + Columns - 1) / Columns * Cell;
        for (int i = 0; i < Script.Length; i++)
        {
            int[] m = Array.ConvertAll(map.ReadLine().Split(' '), s => int.Parse(s, CultureInfo.InvariantCulture));
            var source = new Rectangle(i % Letters * SignatureCell + 2, top + i / Letters * SignatureCell + 2, m[2], m[3]);
            Script[i] = (source, new Vector2(m[0], m[1]));
        }
        _atlas = ModContent.Request<Texture2D>(Mod.Name + "/" + Folder + "Ink");
    }

    public override void Unload()
    {
        _atlas = null;
        Glyphs.Clear();
    }

    private static (int Slot, int Advance) Glyph(char c) =>
        Glyphs.TryGetValue(c, out var glyph) ? glyph : Glyphs['?'];

    private static float Pulse(float distance)
    {
        float value = Math.Max(0f, 1 - distance * distance);
        return value * value;
    }

    private static void Glint(SpriteBatch batch, Vector2 point, float size, float strength)
    {
        if (strength < .04f)
            return;

        // A copper center stays visible against the paper. Keep both soft edges inside the UI pass.
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var glow))
            batch.Draw(glow, point, glow.Bounds, new Color(255, 180, 70) * (.48f * strength),
                0, new Vector2(glow.Width * .5f), size * 1.24f / glow.Width, SpriteEffects.None, 0f);
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            batch.Draw(star, point, star.Bounds, new Color(200, 104, 22) * strength, .18f,
                new Vector2(star.Width * .5f), size * (.65f + strength * .4f) / star.Width, SpriteEffects.None, 0f);
    }

    // Keep the same seven handwritten glyphs in flight. Reading the name backwards reveals REFRAIN.
    private const string JoinedName = "NIARFER";

    internal static void Signature(SpriteBatch batch, Vector2 center, float size, Color color, float seconds)
    {
        float time = seconds % 9f;
        float write = MathHelper.SmoothStep(0, 1, (seconds - 1.18f) / .82f);
        if (write <= 0)
            return;

        float tip = (write - .5f) * 280;
        float join = MathHelper.SmoothStep(0, 1, (time - 2.45f) / .55f);
        float reveal = MathHelper.SmoothStep(0, 1, (time - 5.45f) / .6f);
        float close = MathHelper.SmoothStep(0, 1, (time - 8f) / .65f);
        float scale = size / 68f;
        float spacing = size * .73f;
        const int middle = Letters / 2;
        for (int i = 0; i < Letters; i++)
        {
            int reverse = Letters - 1 - i;
            var name = Script[i];
            var refrain = Script[Letters + reverse];
            var start = center + name.Offset * scale;
            var end = center + new Vector2(0, size * .45f) + refrain.Offset * scale;
            var slot = center + new Vector2((i - middle) * spacing, 0);

            if (join < 1)
            {
                // Crop the shaped glyph without moving its left edge. Adjacent strokes still join.
                int visible = Math.Min(name.Source.Width, (int)(tip - name.Offset.X + name.Source.Width * .5f));
                if (visible > 0)
                {
                    var clip = new Rectangle(name.Source.X, name.Source.Y, visible, name.Source.Height);
                    batch.Draw(_atlas.Value, Vector2.Lerp(start, slot, join), clip, color * (1 - join), 0f,
                        new Vector2(name.Source.Width, name.Source.Height) * .5f, scale, SpriteEffects.None, 0f);
                }
            }

            if (join > 0 && reveal < 1)
            {
                // Outer pair first. Lift before moving sideways to clear the stationary letters.
                int pair = Math.Min(i, reverse);
                float travel = i == middle ? 0 : Math.Clamp((time - 3.45f - pair * .53f) / .5f, 0, 1);
                float lift = MathHelper.SmoothStep(0, 1, Math.Min(travel, 1 - travel) / .17f);
                float x = (i - middle) * spacing * MathHelper.SmoothStep(1, -1, travel);
                float y = (i < middle ? -1 : 1) * size * .66f * lift;
                var point = Vector2.Lerp(Vector2.Lerp(start, center + new Vector2(x, y), join), end, reveal);
                var ink = Color.Lerp(color, new Color(178, 62, 46), lift);
                int cell = Glyph(JoinedName[i]).Slot + 1;
                var source = new Rectangle(cell % Columns * Cell, cell / Columns * Cell, Cell, Cell);
                batch.Draw(_atlas.Value, point, source, ink * (join * (1 - reveal)), 0f,
                    new Vector2(Cell * .5f), size * .69f / Em, SpriteEffects.None, 0f);
            }

            if (reveal > 0)
            {
                // One pulse touches matching letters on both lines, travelling in opposite directions.
                float echo = Pulse((time - 6.28f - reverse * .19f) / .23f);
                var ink = Color.Lerp(color, new Color(188, 100, 20), echo);
                float nameScale = scale * (.82f + .18f * close);
                var above = center + new Vector2(0, -size * .46f * (1 - close)) + name.Offset * nameScale;
                DrawScript(batch, name.Source, above, nameScale, ink * reveal);
                if (close < 1)
                {
                    var below = Vector2.Lerp(center + new Vector2((reverse - middle) * spacing, 0), end, reveal);
                    DrawScript(batch, refrain.Source, below, scale, ink * (reveal * (1 - close)));
                }
            }
        }
        if (write < 1)
            Glint(batch, center + new Vector2(tip, 8 * MathF.Sin(write * 24)) * scale, size, MathF.Sin(write * MathF.PI));
    }

    private static void DrawScript(SpriteBatch batch, Rectangle source, Vector2 point, float scale, Color color) =>
        batch.Draw(_atlas.Value, point, source, color, 0f, new Vector2(source.Width, source.Height) * .5f,
            scale, SpriteEffects.None, 0f);
}
