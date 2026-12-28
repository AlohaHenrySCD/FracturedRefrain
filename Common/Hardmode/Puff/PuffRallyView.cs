using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.Puff;

public sealed partial class PuffCaptain
{
    private const int BreakFrames = 20;
    private static readonly Color Spray = new(66, 202, 255, 0);
    private static readonly Color Ink = new(17, 25, 55);
    private static readonly Color Wine = new(83, 6, 30);

    // The wave crest is 102 px from the centre. The diamond's bright body is
    // about 52 x 76 px, well inside the translucent fringe of its 128 px atlas.
    private static void Ripple(SpriteBatch batch, Vector2 p, float radius, Color tint) =>
        batch.Draw(wave.Value, p, null, tint, 0, new Vector2(128), radius / 102f, SpriteEffects.None, 0);

    private static void Drop(SpriteBatch batch, Vector2 p, float width, float height, Color tint, float angle = 0) =>
        batch.Draw(diamond.Value, p, null, tint, angle, new Vector2(64),
            new Vector2(width / 52f, height / 76f), SpriteEffects.None, 0);

    private void DrawRallyStage(SpriteBatch batch, Vector2 center, bool show)
    {
        // Only the synchronized stun confirms the hit. During a delayed return
        // the predicted ball can already be at the captain, with the shield up.
        bool broken = Move == Act.Stunned;
        float progress = broken ? Tick / (float)BreakFrames : 0;
        if (show)
        {
            float spread = progress * (2 - progress);
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 10; i++)
            {
                float fall = ((int)(Main.GameUpdateCount % 96) + i * 37 + side * 9 + 96) % 96 / 96f;
                float x = 16 + 17 * i + 11 * MathF.Sin(fall * 5 + i) + spread * (112 + i * 8);
                float y = 350 * (fall - .5f) + progress * (210 * progress - 148);
                Vector2 p = center + new Vector2(side * x, y);
                float opacity = 4 * fall * (1 - fall) * (1 - progress);
                float lean = -side * (.05f + spread * .72f);
                Drop(batch, p, 11, 142 - spread * 96, Spray * (.17f * opacity), lean);
                Drop(batch, p + new Vector2(side * 4, 36), 5, 13, Spray * (.74f * opacity), lean);
            }
        }
        if (broken)
        {
            Ripple(batch, center, 72 + Tick * 6, new Color(174, 240, 255, 0) * (1 - progress));
            return;
        }

        if (phase == 3) DrawFinaleRays(batch, center);
        Ripple(batch, center, 72, Spray * .58f);
        if (first.Phase == Flight.Serve)
            Ripple(batch, center, 76 + Math.Max(0, ServeTime + PuffRules.Grace - first.Age), Color.OrangeRed * .68f);
    }

    // The relay overwrites Landing. Retain the original fan on this client
    // until the shield breaks. Never invent an aim when joining mid-return.
    private Vector2[] finaleRays;
    private bool hasFinaleRays;

    // Track the serve even outside the viewport, where PreDraw may skip whole rounds.
    private void RememberFinaleRays()
    {
        if (Move != Act.Serve || phase != 3 || first.Idle)
        {
            hasFinaleRays = false;
            return;
        }
        if (first.Phase == Flight.Serve)
        {
            finaleRays ??= new Vector2[9];
            for (int i = 0; i < finaleRays.Length; i++) finaleRays[i] = FinaleRay(i - 4);
            hasFinaleRays = true;
        }
    }

    private void DrawFinaleRays(SpriteBatch batch, Vector2 center)
    {
        if (!hasFinaleRays) return;

        float strength = first.Phase == Flight.Serve ? .85f : .54f;
        foreach (Vector2 ray in finaleRays)
        {
            float angle = ray.ToRotation() - MathHelper.PiOver2;
            for (int i = 0; i < 3; i++)
            {
                Vector2 p = center + ray * (184 + 232 * i);
                Drop(batch, p, 7, 200, Wine * strength, angle);
                Drop(batch, p, 3, 200, Color.OrangeRed * strength, angle);
            }
            Drop(batch, center + ray * (100 + Tick * 8 % 660), 6, 18, Color.OrangeRed * strength, angle);
        }
    }

    private static void Thorns(SpriteBatch batch, Vector2 center, float radius)
    {
        Ripple(batch, center, radius, Wine);
        for (int i = 0; i < 10; i++)
        {
            float angle = i * MathHelper.TwoPi / 10;
            Vector2 p = center + angle.ToRotationVector2() * (radius + 5);
            Drop(batch, p, 12, 21, Wine, angle + MathHelper.PiOver2);
            Drop(batch, p, 6, 15, Color.Crimson, angle + MathHelper.PiOver2);
        }
    }

    private Flight lastWindowEnd;
    private bool waitingForResult;

    private void UpdateCatchCue()
    {
        // Prediction stops at the last legal frame. Light that frame once,
        // then dim the cue while waiting for the server to resolve this flight.
        bool atEnd = first.Phase is Flight.Serve or Flight.Relay &&
            first.Age == first.Duration + PuffRules.Grace;
        waitingForResult = atEnd && lastWindowEnd == first.Phase;
        lastWindowEnd = atEnd ? first.Phase : Flight.Idle;
    }

    private void DrawMark(SpriteBatch batch, Vector2 mark, Ball ball, bool fake)
    {
        int remaining = ball.Duration - ball.Age;
        if (fake)
        {
            Ripple(batch, mark, Reach + Math.Max(0, remaining), Color.DarkRed);
            Thorns(batch, mark, Reach);
            return;
        }

        bool relay = ball.Phase == Flight.Relay;
        bool eligible = !relay || ball.Receiver != Main.myPlayer;
        bool open = eligible && !waitingForResult && PuffRules.Window(ball.Age, ball.Duration);
        Color cue = relay ? Color.LawnGreen : Color.DeepSkyBlue;
        Ripple(batch, mark, Reach + 3, Ink * .85f);
        Ripple(batch, mark, Reach, cue);
        if (eligible)
        {
            // Cross the fixed mark on the exact beat and keep closing through
            // the late grace period. Leave the centre empty for the incoming ball.
            float radius = Reach + Math.Max(-PuffRules.Grace, remaining);
            Ripple(batch, mark, radius + 2, Ink * (open ? .85f : .4f));
            Ripple(batch, mark, radius, Color.White * (open ? 1f : .46f));
        }
        if (relay)
        {
            // Keep green visible even on the single frame when the rings align.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 p = mark + Vector2.UnitX * (side * (Reach + 10));
                Drop(batch, p, 14, 24, Ink);
                Drop(batch, p, 10, 19, cue);
            }
        }
    }

    private void DrawWake(SpriteBatch batch, Vector2 screen, Ball ball)
    {
        // Sample a copy of the synchronized arc. Each pair of droplets curls
        // up and out, then converges on the ball without keeping a trail buffer.
        Ball sample = ball;
        int count = ball.Phase == Flight.Return ? 7 : 10;
        Vector2 next = ball.Position(NPC.Center);
        for (int i = 1; i <= count && i <= ball.Age; i++)
        {
            sample.Age = ball.Age - i;
            Vector2 p = sample.Position(NPC.Center);
            float t = i / (float)count;
            Vector2 tangent = (next - p).SafeNormalize(Vector2.UnitY);
            Vector2 normal = new(-tangent.Y, tangent.X);
            float angle = tangent.ToRotation() - MathHelper.PiOver2;
            Vector2 crest = p - screen - Vector2.UnitY * (38 * t * t);
            Vector2 offset = normal * (5 + 16 * MathF.Sin(t * MathHelper.Pi));
            Drop(batch, crest + offset, 8 - 5 * t, 26 - 18 * t, Spray * (.85f - .72f * t), angle);
            Drop(batch, crest - offset, 5, 14 - 8 * t, Spray * (.68f - .6f * t), angle);
            next = p;
        }
    }

    private void DrawBall(SpriteBatch batch, Vector2 screen, Ball ball, bool fake)
    {
        if (ball.Idle) return;
        if (!fake) DrawWake(batch, screen, ball);
        if (ball.Phase != Flight.Return) DrawMark(batch, ball.Landing - screen, ball, fake);
        Vector2 point = ball.Position(NPC.Center) - screen;
        if (ballArt is { IsLoaded: true })
            batch.Draw(ballArt.Value, point, null, fake ? Color.Crimson : Color.White,
                ball.Age * .11f, ballArt.Value.Size() / 2, 1f, SpriteEffects.None, 0);
        if (fake)
        {
            Thorns(batch, point, 26);
            return;
        }

        Ripple(batch, point, 28, Ink);
        Ripple(batch, point, 26, Color.Gold);
        if (ball.Phase == Flight.Serve && ball.Age < 8)
            Shine(batch, point + new Vector2(13, -17), Honey * (1 - ball.Age / 8f), 92);
        Drop(batch, point + new Vector2(-16, -20), 6, 11, new Color(255, 216, 104, 0) * .76f);
        if (ball.Pause > 0)
            Ripple(batch, point, 90 - ball.Pause * 10, Color.White * (.4f + .12f * ball.Pause));
    }
}
