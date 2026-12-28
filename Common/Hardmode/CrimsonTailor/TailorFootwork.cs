using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    // The rear knee hangs behind the sash in the portrait. Foreshorten
    // that leg in depth, keeping the same pivots for drawing and posing.
    private readonly record struct Leg(Vector2 Hip, float Thigh, float Shin, float Boot, bool Flip, float Length)
    {
        internal Vector2 Knee => Hip + new Vector2(0, 40 * Length).RotatedBy(Thigh);
        internal Vector2 Ankle => Knee + new Vector2(0, 38 * Length).RotatedBy(Shin);
    }

    private static Leg Step(int side, Vector2 waist, float pelvis, float trail, float sway,
        float slack, float dive, Leg? prior, int dt, float kneel = 0)
    {
        Vector2 hip = waist + new Vector2(side * 7, 4).RotatedBy(pelvis);
        bool far = side < 0;
        float depth = far ? (1 - dive) * (1 - slack) : 0;
        float length = 1 - .18f * depth;
        float bend = .09f + .21f * depth - .03f * slack + .035f * sway;
        trail += MathHelper.Lerp(.075f + .07f * depth + .032f * sway, -.025f * side, dive);
        // The near knee rises to the sash and the far shin folds back.
        // Stagger the two boots so they remain legible in silhouette.
        bend = MathHelper.Lerp(bend, far ? 1.34f : 2.04f, kneel);
        trail = MathHelper.Lerp(trail, far ? -.83f : -.32f, kneel);
        if (prior is Leg last)
        {
            // One trailing arc per leg. The far heel catches up a little
            // later, without bending either knee backwards on a reversal.
            float oldBend = side * (last.Shin - last.Thigh);
            float oldTrail = (last.Shin + last.Thigh) * .5f;
            float lag = MathF.Pow(far ? .60f : .53f, dt);
            bend += Math.Min(.24f, .38f * Math.Abs(trail - oldTrail)) * (1 - slack) * (1 - kneel);
            bend = MathHelper.Lerp(bend, oldBend, lag);
            trail = MathHelper.Lerp(trail, oldTrail, lag);
            length = MathHelper.Lerp(length, last.Length, lag);
        }

        float thigh = trail - side * .5f * bend;
        float shin = trail + side * .5f * bend;
        // The toe is already angled out by ~24 degrees in its sprite.
        float boot = shin + side * .41f + .1f * depth + .055f * sway;
        if (prior is Leg before)
            boot += Math.Clamp(before.Boot - boot, -.36f, .36f) * MathF.Pow(.6f, dt);
        return new Leg(hip, thigh, shin, boot, far, length);
    }

    private static void DrawLeg(SpriteBatch batch, Vector2 center, Leg leg, Color tint, float scale = 1)
    {
        void Segment(int x, Vector2 joint, float rotation) =>
            batch.Draw(legs.Value, center + joint * scale, new Rectangle(x, 0, 32, 56), tint, rotation,
                new Vector2(16, 8), new Vector2(1, x == 64 ? 1 : leg.Length) * scale,
                leg.Flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

        Segment(0, leg.Hip, leg.Thigh);
        Segment(32, leg.Knee, leg.Shin);
        Segment(64, leg.Ankle, leg.Boot);
    }
}
