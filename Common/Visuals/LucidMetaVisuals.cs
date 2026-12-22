using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// Read layout from the actual draw calls. Never move the global cursor or mutate the
// host display set. These short-lived client coordinates aren't combat authority.
[Autoload(Side = ModSide.Client)]
public sealed class LucidMetaBossBar : GlobalBossBar
{
    public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams)
    {
        if (!LucidMetaVisuals.Visible || npc is not { active: true })
            return true;

        Vector2 at = drawParams.BarCenter;
        if (npc.ModNPC is CinderWyrm wyrm && wyrm.BattleId != 0)
        {
            // Preserve the other two bars, their shields and the shared resurrection timer.
            int width = Math.Min(238, (Main.screenWidth - 28) / 3);
            foreach (NPC part in Main.ActiveNPCs)
                if (part.ModNPC is UndyingWyrmBase d && d.BattleId == wyrm.BattleId && !d.Down)
                    LucidMetaVisuals.RegisterBar(part, at + Vector2.UnitX * width * (d.Slot - 1), width - 4, 52);
            return true;
        }

        LucidMetaVisuals.RegisterBar(npc, at, drawParams.BarTexture?.Width ?? 456, 48);
        if (Main.LocalPlayer.GetModPlayer<LucidSnapshotPlayer>().BarTargetIndex != npc.whoAmI)
            return true;

        LucidMetaVisuals.Film(spriteBatch, at, 0, .4f, 1f);
        return false;
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class LucidMetaLifeOverlay : ModResourceOverlay
{
    public override void PostDrawResource(ResourceOverlayDrawContext context)
    {
        if (!LucidMetaVisuals.Visible || context.texture is not { IsLoaded: true } asset)
            return;
        if (asset != TextureAssets.Heart && asset != TextureAssets.Heart2 &&
            !asset.Name.Contains("Heart_", StringComparison.Ordinal) &&
            !asset.Name.Contains("HP_", StringComparison.Ordinal))
            return;

        Vector2 start = context.position - context.origin * context.scale;
        Vector2 size = (context.source?.Size() ?? asset.Value.Size()) * context.scale;
        LucidMetaVisuals.RegisterHearts(new Rectangle((int)start.X - 4, (int)start.Y - 4,
            (int)size.X + 8, (int)size.Y + 8));
    }
}

internal static partial class LucidMetaVisuals
{
    private const string Keys = "Mods.FracturedRefrain.Common.LucidSnapshot.Meta.";
    private static readonly Color Ink = new(21, 24, 54);
    private static readonly Color Paper = new(255, 242, 220);
    private static readonly Color Silver = new(171, 194, 255);
    private static Rectangle _hearts;
    private static readonly (Rectangle Bounds, NPC Target, int Type)[] Bars = new (Rectangle, NPC, int)[8];
    private static readonly Rectangle[] Hearts = new Rectangle[96];
    private static int _barCount, _heartCount;
    private static bool _throwTarget;
    private static ulong _heartsTick, _barTick;

    // Main.mouseX changes scale between ProcessTriggers, world, and UI layers.
    private static Vector2 Pointer => new Vector2(PlayerInput.MouseX, PlayerInput.MouseY) / Main.UIScale;
    private static bool HasInterface => !Main.dedServ && !Main.gameMenu && !Main.hideUI && !Main.mapFullscreen &&
        Main.LocalPlayer is { active: true, dead: false };
    internal static bool Visible => HasInterface && Main.LocalPlayer.GetModPlayer<LucidSnapshotPlayer>().Equipped;
    internal static bool OverHearts
    {
        get
        {
            if (!HasInterface || Main.GameUpdateCount - _heartsTick > 3)
                return false;
            Point pointer = Pointer.ToPoint();
            for (int i = 0; i < _heartCount; i++)
                if (Hearts[i].Contains(pointer))
                    return true;
            return false;
        }
    }

    internal static int HoveredBossIndex => HitBar(out _);

    private static int HitBar(out Rectangle bar)
    {
        bar = default;
        if (!HasInterface || Main.GameUpdateCount - _barTick > 3)
            return -1;
        Point pointer = Pointer.ToPoint();
        for (int i = _barCount - 1; i >= 0; i--)
        {
            var (bounds, npc, type) = Bars[i];
            if (bounds.Contains(pointer) && npc.active && npc.type == type &&
                (uint)npc.whoAmI < Main.maxNPCs && Main.npc[npc.whoAmI] == npc)
            {
                bar = bounds;
                return npc.whoAmI;
            }
        }
        return -1;
    }

    internal static void BeginHudFrame()
    {
        if (_barCount > 0)
            Array.Clear(Bars, 0, _barCount);
        _hearts = Rectangle.Empty;
        _barCount = _heartCount = 0;
    }

    internal static void Reset()
    {
        BeginHudFrame();
        _heartsTick = _barTick = 0;
        _throwTarget = false;
        ResetDialogue();
    }

    internal static void RegisterBar(NPC npc, Vector2 at, int width, int height)
    {
        Rectangle bounds = new((int)at.X - width / 2, (int)at.Y - height / 2, width, height);
        if (_barCount >= Bars.Length || !npc.boss || LucidSnapshotPlayer.DamageRoot(npc) != npc ||
            !LucidSnapshotPlayer.CanStrike(Main.LocalPlayer, npc))
            return;
        Bars[_barCount++] = (bounds, npc, npc.type);
        _barTick = Main.GameUpdateCount;
    }

    internal static void RegisterHearts(Rectangle rect)
    {
        if (_heartCount == Hearts.Length)
            return;
        Hearts[_heartCount++] = rect;
        _hearts = _hearts.IsEmpty ? rect : Rectangle.Union(_hearts, rect);
        _heartsTick = Main.GameUpdateCount;
    }

    private static void PaperPiece(SpriteBatch sb, Vector2 at, float w, float h, Color c, float angle = 0f)
    {
        sb.Draw(TextureAssets.MagicPixel.Value, at, new Rectangle(0, 0, 1, 1), c, angle, new Vector2(.5f),
            new Vector2(w, h), SpriteEffects.None, 0);
    }

    private static void Glint(SpriteBatch sb, Vector2 at, float size, float alpha, bool star = false)
    {
        if (alpha > 0 && ModVfxAssets.TryGet(star ? ModVfxAssets.StarFlare4Pt : ModVfxAssets.BloomCircle, out var tex))
            sb.Draw(tex, at, null, (star ? new Color(255, 236, 210, 0) : new Color(155, 181, 255, 0)) * alpha,
                0f, tex.Size() * .5f, size / tex.Width, SpriteEffects.None, 0f);
    }

    private static void Caption(SpriteBatch sb, Vector2 at, string text, Color color, float alpha = 1f)
    {
        Vector2 size = FontAssets.MouseText.Value.MeasureString(text);
        float scale = Math.Min(.88f, (Main.screenWidth - 32f) / Math.Max(size.X, 1f));
        float half = size.X * scale * .5f + 10;
        at.X = Math.Clamp(at.X, half, Main.screenWidth - half);
        at.Y = Math.Clamp(at.Y, 18f, Main.screenHeight - 18f);
        PaperPiece(sb, at, half * 2f, size.Y * scale + 5, Ink * (.82f * alpha));
        Utils.DrawBorderString(sb, text, at, color * alpha, scale, .5f, .5f);
    }

    // A flexible strip of exposed stock. Perforations stay attached to each frame
    // while its loose end sags. The width of the emulsion tracks remaining life.
    internal static void Film(SpriteBatch sb, Vector2 at, float fraction, float alpha, float scale)
    {
        float time = Main.GlobalTimeWrappedHourly;
        const int frames = 14;
        for (int i = 0; i < frames; i++)
        {
            float x = i - 6.5f;
            float y = alpha < .5f ? 0 : x * x * .27f + MathF.Sin(time * 5 + x * .55f) * 2f;
            float angle = alpha < .5f ? 0 : x * .028f + .05f * MathF.Cos(time * 5 + x * .55f);
            Vector2 p = at + new Vector2(x * 20, y) * scale;
            PaperPiece(sb, p, 21 * scale, 32 * scale, Ink * alpha, angle);
            PaperPiece(sb, p, 18 * scale, 18 * scale, Silver * (.24f * alpha), angle);
            float fill = Math.Clamp(fraction * frames - i, 0, 1);
            if (fill > 0)
            {
                Vector2 center = p + angle.ToRotationVector2() * ((fill - 1) * 9f * scale);
                PaperPiece(sb, center, 18 * fill * scale, 18 * scale, new Color(197, 70, 105) * alpha, angle);
                PaperPiece(sb, center - Vector2.UnitY * 6 * scale, 18 * fill * scale, 3 * scale, Paper * (.65f * alpha), angle);
            }
            Vector2 offset = new Vector2(0, 12).RotatedBy(angle) * scale;
            PaperPiece(sb, p - offset, 7 * scale, 3 * scale, Paper * alpha, angle);
            PaperPiece(sb, p + offset, 7 * scale, 3 * scale, Paper * alpha, angle);
        }
    }

    internal static void DrawTarget(SpriteBatch sb, LucidSnapshotPlayer mp)
    {
        _throwTarget = false;
        int index = mp.BarTargetIndex;
        if ((uint)index >= Main.maxNPCs || Main.npc[index] is not { active: true } target)
            return;
        _throwTarget = target.Hitbox.Distance(Main.MouseWorld) <= 120f;
        DrawFocus(sb, target.Center - Main.screenPosition, Math.Max(target.width, target.height), _throwTarget ? 1 : .56f);
    }

    internal static void DrawFocus(SpriteBatch sb, Vector2 at, float extent, float intensity)
    {
        float t = Main.GlobalTimeWrappedHourly;
        float radius = Math.Clamp(extent * .55f, 18f, 110f);
        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = new Vector2(i < 2 ? -1 : 1, i % 2 == 0 ? -1 : 1);
            Vector2 p = at + corner * (radius + 4 * MathF.Sin(t * 5 + i));
            Glint(sb, p, 32, .54f * intensity);
            Glint(sb, p, 20, intensity, true);
        }
    }

    internal static bool DrawHud()
    {
        if (!Visible)
            return true;

        SpriteBatch sb = Main.spriteBatch;
        LucidSnapshotPlayer mp = Main.LocalPlayer.GetModPlayer<LucidSnapshotPlayer>();
        Vector2 pointer = Pointer;
        if ((uint)mp.BarTargetIndex < Main.maxNPCs && Main.npc[mp.BarTargetIndex] is { active: true } target)
            DrawStolenBar(sb, mp, target, pointer);
        else if (HitBar(out Rectangle bar) >= 0 && !mp.DragActive)
        {
            var keys = LucidSnapshotKeybinds.DreamDragKey?.GetAssignedKeys();
            if (keys is { Count: > 0 })
                Caption(sb, new Vector2(bar.Center.X, bar.Top - 18), Language.GetTextValue(Keys + "Grab", keys[0]), Paper);
        }
        if (mp.DragActive && mp.CapturedCount > 0)
            DrawMarbles(sb, pointer, mp.CapturedCount);
        if (mp.ShutterHoldTicks > 0 || mp.PageTimer > 0)
            DrawPage(sb, mp);
        if (mp.RetakeTimer > 0)
            DrawRetake(sb, mp.RetakeTimer);
        return true;
    }

    private static void DrawStolenBar(SpriteBatch sb, LucidSnapshotPlayer mp, NPC target, Vector2 pointer)
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        bool edge = Math.Min(Math.Min(pointer.X, pointer.Y), Math.Min(size.X - pointer.X, size.Y - pointer.Y)) <= 20;
        bool toss = _throwTarget;
        bool heal = OverHearts;
        Color accent = heal ? new Color(255, 171, 189) : edge ? Color.OrangeRed : toss ? Paper : Silver;
        if (Main.GameUpdateCount - _heartsTick <= 3 && !_hearts.IsEmpty)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 p = _hearts.Center.ToVector2() + Vector2.UnitX * sign * (_hearts.Width * .5f + 2);
                Glint(sb, p, heal ? 72 : 38, heal ? .88f : .38f);
                Glint(sb, p, heal ? 42 : 24, .84f, true);
            }
        }
        float inset = Math.Min(144, size.X * .5f);
        Vector2 at = new(Math.Clamp(pointer.X, inset, size.X - inset), pointer.Y < 100 ? pointer.Y + 42 : pointer.Y - 44);
        Film(sb, at, Math.Clamp(mp.BarFraction, 0, 1), 1, 1);
        Glint(sb, pointer, 46, .75f);
        Glint(sb, pointer, 24, .87f, true);
        string label = heal ? "Heal" : edge ? "Tear" : toss ? "Throw" : "Strip";
        Caption(sb, at + Vector2.UnitY * (pointer.Y < 100 ? 43 : -36),
            $"{target.TypeName}  {Math.Clamp(mp.BarFraction, 0, 1):P0}    {Language.GetTextValue(Keys + label)}", accent);
    }

    private static void DrawMarbles(SpriteBatch sb, Vector2 pointer, int count)
    {
        // A loose string of beads trailing below the cursor, never a sight ring.
        float time = Main.GlobalTimeWrappedHourly;
        int visible = Math.Min(8, count);
        var pearl = TextureAssets.Item[ItemID.WhitePearl];
        if (pearl is not { IsLoaded: true })
        {
            Main.instance.LoadItem(ItemID.WhitePearl);
            pearl = TextureAssets.Item[ItemID.WhitePearl];
        }
        for (int i = 0; i < visible; i++)
        {
            float x = i - (visible - 1) * .5f;
            Vector2 at = pointer + new Vector2(13 * x, 34 - x * x + 2 * MathF.Sin(time * 7 + i));
            Glint(sb, at, 25, .96f);
            if (ModVfxAssets.TryGet(pearl, out var marble))
                sb.Draw(marble, at, null, i % 2 == 0 ? Paper : Silver, .06f * x, marble.Size() * .5f,
                    13f / Math.Max(marble.Width, marble.Height), SpriteEffects.None, 0);
            Glint(sb, at + new Vector2(-2, -2), 15, .92f, true);
        }
        Utils.DrawBorderString(sb, $"×{count}", pointer + new Vector2(0, 51), Paper, .78f, .5f, .5f);
    }
}
