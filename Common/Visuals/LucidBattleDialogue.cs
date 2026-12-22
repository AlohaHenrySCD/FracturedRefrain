using System;
using System.Threading;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;

namespace FracturedRefrain.Common.Visuals;

/// <summary>A single screen-space print attached to the local companion.</summary>
internal static class LucidBattleDialogue
{
    private const int Settle = 24, Read = 180, Exit = 18;
    private readonly record struct Line(string Text, int Priority, bool Yell, bool Barnaby);
    private static Line _active;
    private static int _age, _side, _exitSide;
    private static float _exitVisibility;
    private static Texture2D _paper;
    private static Vector2 _anchor, _size, _viewport;
    private static float _baseScale;
    private static string _first, _second;

    internal static void Say(string text, int priority, bool yell, bool barnaby)
    {
        if (Main.dedServ || string.IsNullOrWhiteSpace(text))
            return;

        // Never replay stale calls after a long animation. Chatter cannot displace
        // a skill cue and repeated requests cannot pin the same print to the screen.
        if (_active.Text != null && (priority < _active.Priority || text == _active.Text ||
            priority == _active.Priority && priority < 2 && _age < Settle + Read))
            return;

        _active = new Line(text, priority, yell, barnaby);
        _age = _side = _exitSide = 0;
        _exitVisibility = 1f;
        _first = _second = null;
    }

    internal static void Update()
    {
        if (_active.Text == null || Main.dedServ)
            return;
        if (Main.gameMenu || Main.LocalPlayer is not { active: true, dead: false } || ++_age >= Settle + Read + Exit)
            _active = default;
    }

    internal static void Reset()
    {
        _active = default;
        _first = _second = null;
        // SubworldLibrary can clear the world on a worker. Only release the old mask on the main thread.
        if (Interlocked.Exchange(ref _paper, null) is { } paper)
            Main.QueueMainThreadAction(paper.Dispose);
    }

    // Reserve the full elastic envelope, so the letters stay still while stretching.
    private static Vector2 Place(Vector2 anchor, Vector2 half, Vector2 viewport, Vector2 pointer, Vector2 mapSize)
    {
        Vector2 min = Vector2.Min(half + new Vector2(10f), viewport * .5f);
        Vector2 max = viewport - min;
        float gap = half.Y + Math.Clamp(viewport.Y * .10f, 62f, 128f);
        float y = anchor.Y - gap;
        if (y < min.Y + 45)
            y = anchor.Y + gap;
        y = Math.Clamp(y, min.Y, max.Y);

        // Resolve the cursor vertically. Never cover it to make room for a map.
        float x = Math.Clamp(anchor.X, min.X, max.X);
        float mapLeft = viewport.X - mapSize.X - min.X;
        float mapBottom = mapSize.Y + min.Y;
        if (y < mapBottom && x > mapLeft)
        {
            if (mapLeft >= min.X)
                x = mapLeft;
            else
                y = Math.Min(max.Y, mapBottom);
        }

        if (MathF.Abs(x - pointer.X) < half.X + 30f && MathF.Abs(y - pointer.Y) < half.Y + 30f)
        {
            float above = pointer.Y - half.Y - 34f;
            float below = pointer.Y + half.Y + 34f;
            if (above >= min.Y && (x <= mapLeft || above >= mapBottom))
                y = above;
            else if (below <= max.Y)
                y = below;
            else if (above >= min.Y && mapLeft >= min.X)
            {
                // Below the map the pointer can cut the remaining vertical strip
                // in two. Reflow to the left of the map before moving back up.
                x = mapLeft;
                y = above;
            }
            else
            {
                float right = pointer.X + half.X + 30f;
                x = right <= max.X ? right : min.X;
            }
        }
        return new Vector2(x, y);
    }

    // Distance from the moving print to the nearest protected region. Include
    // the cursor's body and a small halo around the map frame.
    private static float ExitVisibility(Vector2 center, Vector2 half, Vector2 pointer, Vector2 mapSize, Vector2 viewport)
    {
        float gap = Math.Max(Math.Abs(center.X - pointer.X) - half.X,
                             Math.Abs(center.Y - pointer.Y) - half.Y) - 12f;
        if (mapSize.X > 0f && mapSize.Y > 0f)
        {
            float mapGap = Math.Max(viewport.X - mapSize.X - center.X - half.X, center.Y - half.Y - mapSize.Y);
            gap = Math.Min(gap, mapGap);
        }
        return MathHelper.SmoothStep(0f, 1f, Math.Clamp(gap / 44f, 0f, 1f));
    }

    // The shipped lines fit within two rows. Split close to the middle, keeping
    // Latin words intact and trailing punctuation on the preceding line.
    private static void Layout(DynamicSpriteFont font, Vector2 viewport, float scale)
    {
        _viewport = viewport;
        _baseScale = scale;
        _first = _active.Text;
        _second = null;
        _size = font.MeasureString(_first);
        float available = viewport.X * .44f;
        if (_size.X * scale <= available)
            return;

        int split = -1;
        bool words = _first.Contains(' ');
        float best = float.MaxValue;
        for (int i = 1; i < _first.Length - 1; i++)
        {
            if (words ? _first[i] != ' ' : char.IsPunctuation(_first[i]) || char.IsLowSurrogate(_first[i]))
                continue;
            float balance = Math.Abs(_first.Length * .5f - i);
            if (balance < best)
            {
                best = balance;
                split = i;
            }
        }
        if (split > 0)
        {
            _second = _first[split..].TrimStart();
            _first = _first[..split].TrimEnd();
            Vector2 a = font.MeasureString(_first);
            Vector2 b = font.MeasureString(_second);
            _size = new Vector2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y) * 2);
        }
    }

    internal static bool Draw()
    {
        if (_active.Text == null || Main.dedServ || Main.gameMenu || Main.mapFullscreen || Main.hideUI ||
            Main.LocalPlayer is not { active: true, dead: false } player)
            return true;

        Vector2 viewport = new(Main.screenWidth, Main.screenHeight);
        if (viewport.X < 1 || viewport.Y < 1)
            return true;

        var mp = player.GetModPlayer<LucidSnapshotPlayer>();
        Vector2 world = mp.CompanionInitialized ? mp.CompanionPos : player.Center;
        Vector2 projected = Vector2.Transform(world - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        if (!float.IsFinite(projected.X) || !float.IsFinite(projected.Y))
            return true;

        var font = FontAssets.MouseText.Value;
        float preferred = Math.Clamp(viewport.Y / 720f, 1.25f, 2.6f) * (_active.Yell ? 1.24f : 1.07f);
        if (_side == 0 || _viewport != viewport || Vector2.DistanceSquared(_anchor, projected) > 400f * 400f)
        {
            _anchor = projected;
            _side = projected.X < viewport.X * .5f ? -1 : 1;
        }
        else
            _anchor = Vector2.Lerp(_anchor, projected, .24f);

        if (_first == null || _viewport != viewport || _baseScale != preferred)
            Layout(font, viewport, preferred);

        Vector2 map = Vector2.Zero;
        if (Main.mapEnabled && Main.mapStyle == 1)
            map = new Vector2(viewport.X - Main.miniMapX * Main.MapScale + 22f,
                (Main.miniMapY + Main.miniMapHeight) * Main.MapScale + 22f);

        // Even a two-line print must fit in the open column on a small viewport.
        float width = Math.Min(viewport.X * .44f, Math.Max(96f, (viewport.X - map.X - 78f) / 1.16f));
        float scale = Math.Min(preferred, Math.Min(width / Math.Max(1f, _size.X),
                                                  viewport.Y * .115f / Math.Max(1f, _size.Y)));
        Vector2 half = _size * scale * .58f + new Vector2(28f, 16f + _size.X * scale * .025f);
        Vector2 pointer = new(PlayerInput.MouseX, PlayerInput.MouseY);
        Vector2 center = Place(_anchor, half, viewport, pointer, map);
        float t = Math.Clamp(_age / (float)Settle, 0f, 1f);
        float outT = Math.Clamp((_age - Settle - Read) / (float)Exit, 0f, 1f);
        float travel = outT * outT * outT;
        float decay = (1f - t) * (1f - t);
        float shake = _active.Yell ? MathF.Sin(_age * 2.3f) * 3f * decay : 0f;
        float angle = _side * (.022f + .048f * decay + .08f * travel);
        float alpha = Math.Clamp(t * 6f, 0f, 1f) * (1f - outT * outT);
        float bounce = decay * decay * decay;
        Vector2 stretch = new(1f - .62f * bounce * MathF.Cos(t * 11f), 1f - .84f * bounce * MathF.Cos(t * 8f));
        stretch *= new Vector2(1f + .52f * travel, 1f - .82f * travel);
        center += new Vector2(-_side * decay * 18f, shake + decay * 10f);
        Vector2 paperSize = (_size * scale + new Vector2(60, 28)) * stretch;
        if (outT > 0f)
        {
            // Commit to one direction. A crossing pointer must never reverse the exit.
            if (_exitSide == 0)
            {
                bool mapAhead = map.X > 0f && center.Y - half.Y < map.Y;
                bool cursorAhead = Math.Abs(pointer.Y - center.Y) < half.Y + 30f;
                _exitSide = mapAhead ? -1 : cursorAhead ? (pointer.X < center.X ? 1 : -1) : _side;
            }
            center.X += _exitSide * travel * viewport.X;

            // Include the tilted second sheet and its shadow in the moving envelope.
            Vector2 tilted = new Vector2(paperSize.Y, paperSize.X) * (Math.Abs(angle) + .013f);
            Vector2 bounds = (paperSize + tilted) * .5f + new Vector2(3f, 4f);
            _exitVisibility = Math.Min(_exitVisibility, ExitVisibility(center, bounds, pointer, map, viewport));
            if (_exitVisibility <= 0f)
                return true;
            alpha *= _exitVisibility;
        }

        SpriteBatch sb = Main.spriteBatch;
        Color accent = _active.Barnaby ? new Color(255, 202, 113) : new Color(255, 150, 175);
        DrawPrint(sb, center, paperSize, angle, accent, alpha);
        Vector2 axes = stretch * scale;
        Vector2 offset = Vector2.UnitY.RotatedBy(angle) * (_size.Y * .25f * axes.Y);
        DrawLine(sb, font, _first, _second == null ? center : center - offset, axes, angle, accent, alpha);
        if (_second != null)
            DrawLine(sb, font, _second, center + offset, axes, angle, accent, alpha);
        return true;
    }

    // A small static alpha mask keeps the torn edge stable during the paper's motion.
    // Build only on the drawing thread. Both ragged ends taper into loose fibres.
    private static Texture2D MakePaper(GraphicsDevice device)
    {
        const int w = 224, h = 48;
        var mask = new Color[w * h];
        var noise = new Random(1920);
        for (int x = 0; x < w; x++)
        {
            float edge = MathF.Abs(2f * x / w - 1f);
            float height = 20f - 14f * MathF.Pow(edge, 9f);
            float ripple = 1.5f * MathF.Sin(x * .12f) + .65f * MathF.Sin(x * .43f);
            float top = 24f - height + ripple + noise.Next(-2, 3);
            float bottom = 24f + height + ripple + noise.Next(-2, 3);
            for (int y = 0; y < h; y++)
            {
                float d = Math.Min(y - top, bottom - y);
                float feather = Math.Clamp(1f - edge * edge * edge + .06f * MathF.Sin(y * 1.7f), 0f, 1f);
                mask[y * w + x] = Color.White * (Math.Clamp(d + .5f, 0f, 1f) * feather);
            }
        }
        var texture = new Texture2D(device, w, h);
        texture.SetData(mask);
        return texture;
    }

    private static void DrawPrint(SpriteBatch sb, Vector2 at, Vector2 size, float angle, Color accent, float alpha)
    {
        if (_paper == null || _paper.IsDisposed)
            _paper = MakePaper(sb.GraphicsDevice);

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
        {
            Vector2 stretch = size * new Vector2(1.7f, 2.1f) / bloom.Size();
            sb.Draw(bloom, at, null, new Color(15, 13, 47) * (.8f * alpha), angle,
                bloom.Size() * .5f, stretch, SpriteEffects.None, 0f);
            sb.Draw(bloom, at - new Vector2(size.X * .31f, size.Y * .34f), null,
                new Color(accent.R, accent.G, accent.B, (byte)0) * (.29f * alpha), angle,
                bloom.Size() * .5f, stretch * .54f, SpriteEffects.None, 0f);
        }

        Vector2 origin = _paper.Size() * .5f;
        sb.Draw(_paper, at + new Vector2(2f, 3f), null, accent * (.57f * alpha), angle + .013f, origin,
            size / _paper.Size(), SpriteEffects.FlipHorizontally, 0f);
        sb.Draw(_paper, at, null, new Color(25, 23, 64) * (.86f * alpha), angle, origin,
            size / _paper.Size(), SpriteEffects.None, 0f);
    }

    private static void DrawLine(SpriteBatch sb, DynamicSpriteFont font, string text, Vector2 at, Vector2 scale,
        float angle, Color accent, float alpha)
    {
        Vector2 origin = font.MeasureString(text) * .5f;
        Color ink = new Color(15, 12, 49) * alpha;
        float radius = Math.Max(2.5f, scale.Y * 2.15f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 step = (MathHelper.PiOver4 * i).ToRotationVector2() * radius;
            sb.DrawString(font, text, at + step, ink, angle, origin, scale, SpriteEffects.None, 0f);
        }
        sb.DrawString(font, text, at + Vector2.UnitY * (radius * .54f), accent * alpha, angle,
            origin, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, at, new Color(255, 248, 221) * alpha, angle, origin, scale, SpriteEffects.None, 0f);
    }
}
