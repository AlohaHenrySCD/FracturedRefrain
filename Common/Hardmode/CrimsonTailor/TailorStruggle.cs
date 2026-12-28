using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    private static float Snare(int beat) => Hold(beat, 21, 35, 64, 81);
    private static float ClampThread(int beat) => Hold(beat, 46, 53, 64, 74);

    // All times here are relative to the first break, including the last
    // second before it. Reconstruct either grip even on a late join.
    private readonly record struct Suspension(Vector2 Waist, float Lean, float Turn, Blade Left, Blade Right);

    private static Blade ReleasePose(int side, int tick)
    {
        Suspension pose = Suspend(tick);
        return side < 0 ? pose.Left : pose.Right;
    }

    private static Suspension Suspend(int tick)
    {
        float stretch = Ramp(tick, -60, -15);
        float drop = Ramp(tick, 11, 19);
        float fall = Math.Max(0, tick - 19) / 17f;
        fall *= fall;
        float lean = -.1f * stretch + .61f * drop + .4f * fall;
        float turn = .08f * stretch + .27f * drop - .31f * fall;
        // Swing the waist under the left epaulette. It carries the weight
        // until the final break, then follows the whole costume down.
        Vector2 anchor = new(-25 - 6 * stretch, -47 - 17 * stretch + 128 * fall);
        Vector2 collar = anchor - new Vector2(-25, -5).RotatedBy(lean + turn);
        Vector2 waist = collar + new Vector2(0, 42).RotatedBy(lean);
        Blade Arm(int side)
        {
            Vector2 socket = collar + new Vector2(side * 25, 0).RotatedBy(lean + turn);
            int age = tick - (side > 0 ? 0 : 5);
            float fling = Ramp(age, -13, 7);
            float slack = Ramp(age, 0, 13);
            float lift = 2.09f + .56f * stretch - .6f * fling;
            float upper = MathHelper.PiOver2 - side * MathHelper.Lerp(lift, .15f, slack);
            float angle = MathHelper.PiOver2 - side * MathHelper.Lerp(lift + .09f, .04f, slack);
            Vector2 elbow = socket + upper.ToRotationVector2() * 27;
            Vector2 hand = elbow + angle.ToRotationVector2() * 35;
            Blade blade = new(Vector2.Zero, angle, socket, elbow);
            return blade with { Pin = hand - blade.Loop(side) };
        }
        return new(waist, lean, turn, Arm(-1), Arm(1));
    }
}
