using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Common.UI;

public sealed partial class MidnightTrainSystem
{
    // Measurements are in UI pixels, shared by drawing and input. Keep the
    // centre clear for the rider even at low resolution / high UI zoom.
    private float Scale => ScaleFor(Main.screenWidth, Main.screenHeight);
    private float ScaleFor(int width, int height) => view == View.Ride
        ? Math.Min(2.5f, Math.Min((width - 32f) / 260f, height / 350f))
        : Math.Min(2.5f, Math.Min((width - 32f) / 224f, (height * 0.23f - 5) / 60f));
    private static Vector2 Centre => CentreFor(Main.screenWidth, Main.screenHeight);
    private static Vector2 CentreFor(int width, int height) => new(width / 2, (int)(height * 0.27f));

    private static float Ease(int time, int start, int end) =>
        MathHelper.SmoothStep(0f, 1f, (time - start) / (float)(end - start));

    private void DrawRide()
    {
        float s = Scale;
        float arrival = Ease(ticks, 93, 191);
        float departure = Ease(ticks, 439, Duration);
        float opacity = Ease(ticks, 104, 164) * (1 - departure);
        Vector2 centre = Centre;
        Vector2 topLeft = centre + new Vector2(-130 + 130 * (arrival - 1) + departure * 108,
            -48 + MathF.Round(MathF.Sin(ticks * 0.11f))) * s;
        var batch = Main.spriteBatch;
        float mist = Ease(ticks, 0, 70) * (1 - Ease(ticks, 455, Duration));
        Vector2 drift = new(22 * s * MathF.Sin(ticks / 74f), 0);
        batch.Draw(fog.Value, centre + drift, null, new Color(46, 67, 100) * mist, 0,
            new Vector2(145, 55), 1.25f * s, SpriteEffects.None, 0);

        if (opacity > 0)
        {
            batch.Draw(carriage.Value, topLeft, null, Color.White * opacity, 0, Vector2.Zero, s, SpriteEffects.None, 0);
            DrawPassengers(topLeft, s, opacity);
        }
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D halo))
        {
            float light = Ease(ticks, 6, 64) * (1 - departure);
            Vector2 lamp = topLeft + new Vector2(250 - 55 * (1 - Ease(ticks, 0, 116)), 49) * s;
            Glow(lamp, 95, new Color(240, 123, 32, 0) * light);
            Glow(lamp, 23, new Color(255, 229, 148, 0) * light);
            Glow(topLeft + new Vector2(10, 49) * s, 68, new Color(215, 104, 42, 0) * opacity);

            void Glow(Vector2 p, float size, Color tint) => batch.Draw(halo, p, null, tint, 0,
                new Vector2(halo.Width, halo.Height) / 2, size * s / halo.Width, SpriteEffects.None, 0);
        }

        float veil = 0.18f + 0.58f * (1 - arrival + departure);
        batch.Draw(fog.Value, centre - drift, null, Color.White * (mist * veil), 0,
            new Vector2(145, 48), s, SpriteEffects.FlipHorizontally, 0);
    }

    private void DrawPassengers(Vector2 origin, float scale, float opacity)
    {
        var batch = Main.spriteBatch;
        bool lookingDown = ticks >= 366;
        float nod = Ease(ticks, 354, 383);
        Color tint = Color.White * opacity;
        Vector2 At(float x, float y) => origin + new Vector2(x, y) * scale;
        void Part(Rectangle source, float x, float y, Vector2 pivot, float angle = 0) =>
            batch.Draw(passenger.Value, At(x, y), source, tint, angle, pivot, scale, SpriteEffects.None, 0);

        // The girl's hand follows the wrist twice. She lets go, then reaches
        // in the opposite direction while the third wave finishes on its own.
        Part(new Rectangle(lookingDown ? 32 : 0, 0, 32, 36), 121 - nod, 58,
            new Vector2(16, 33), -0.10f * nod);
        batch.Draw(doll.Value, At(136, 58), null, tint, 0, new Vector2(10, 22), scale, SpriteEffects.None, 0);
        float wave = Wave(240, 295) + Wave(295, 350) + Wave(386, 438);
        float angle = 1.80f - 1.37f * wave;
        Part(new Rectangle(66, 2, 7, 13), 143, 51, new Vector2(3, 11), angle);
        if (!lookingDown)
            Part(new Rectangle(76, 2, 7, 12), 141, 53, new Vector2(3, 9), angle);
        float search = nod * MathF.Sin((ticks - 370) * 0.17f);
        Part(new Rectangle(67, 21, 7, 5), 122 - 10 * nod + search * 3, 53 + 3 * nod + search, new Vector2(3, 2));
        // Cover the bottom of the sprites with the brass window sill.
        batch.Draw(carriage.Value, At(99, 59), new Rectangle(99, 59, 62, 5), tint, 0,
            Vector2.Zero, scale, SpriteEffects.None, 0);

        float Wave(int start, int end) => Ease(ticks, start, start + 22) - Ease(ticks, end - 21, end);
    }

    private void DrawTicket()
    {
        float s = Scale;
        Vector2 corner = Centre - new Vector2(112, 42) * s;
        int row = view == View.Front ? 0 : view == View.Back ? 1 : 2;
        Main.spriteBatch.Draw(ticket.Value, corner, new Rectangle(0, 84 * row, 224, 84), Color.White, 0,
            Vector2.Zero, s, SpriteEffects.None, 0);

        if (view == View.Front)
        {
            Ink("Agency", 94, 20, 149);
            Ink("Service", 94, 43, 129, 1.19f);
            Ink("Departure", 94, 66, 149);
            Ink("Fare", 198, 28, 30);
            Ink("Adult", 198, 51, 30);
        }
        else
        {
            Ink("Note", 94, 31, 155);
            if (view == View.Unfolded)
                Ink("Reply", 94, 54, 155);
        }

        void Ink(string key, int x, int y, int width, float emphasis = 1)
        {
            var font = FontAssets.MouseText.Value;
            string text = Text(key);
            Vector2 size = font.MeasureString(text);
            float zoom = Math.Min(0.52f * emphasis, width / size.X) * s;
            Main.spriteBatch.DrawString(font, text, corner + new Vector2(x, y) * s, new Color(79, 42, 43),
                0, size * 0.5f, zoom, SpriteEffects.None, 0);
        }
    }

    private static Rectangle Bounds(Action action, Vector2 p, float s)
    {
        if (action == Action.Unfold)
            return new Rectangle((int)(p.X + 78 * s), (int)(p.Y + 8 * s), (int)(34 * s), (int)(34 * s));
        int column = action == Action.Turn ? -1 : action is Action.Close or Action.Skip ? 1 : 0;
        int w = (int)(72 * s);
        return new Rectangle((int)p.X + column * w - w / 2, (int)(p.Y + 44 * s), w, (int)(16 * s + 5));
    }

    private Action HitTest(Point mouse, Vector2 center, float scale)
    {
        bool Hit(Action action) => Bounds(action, center, scale).Contains(mouse);
        if (view == View.Ride)
            return Hit(Action.Skip) ? Action.Skip : Action.None;
        if (view == View.Back && Main.hardMode && Hit(Action.Unfold))
            return Action.Unfold;
        if (Hit(Action.Turn))
            return Action.Turn;
        if (Hit(Action.Replay))
            return Action.Replay;
        if (Hit(Action.Close))
            return Action.Close;
        Vector2 offset = mouse.ToVector2() - center;
        return offset.X >= -112 * scale && offset.X < 112 * scale &&
            offset.Y >= -42 * scale && offset.Y < 42 * scale ? Action.Paper : Action.None;
    }

    private void DrawActions()
    {
        if (view == View.Ride)
            Button(Action.Skip, "Skip");
        else
        {
            Button(Action.Turn, view == View.Front ? "Turn" : "Return");
            Button(Action.Replay, "Replay");
            Button(Action.Close, "Close");
            if (view == View.Back && Main.hardMode)
                Button(Action.Unfold, "Unfold");
        }

        void Button(Action action, string key)
        {
            Rectangle rect = Bounds(action, Centre, Scale);
            string text = Text(key);
            float scale = Math.Min(Math.Min(1f, Scale * 0.53f), (rect.Width - 4) / FontAssets.MouseText.Value.MeasureString(text).X);
            Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(rect.Center.X, rect.Center.Y),
                hovered == action ? Color.Gold : Color.FloralWhite, scale, 0.5f, 0.5f);
        }
    }
}
