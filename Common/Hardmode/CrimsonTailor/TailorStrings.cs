using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    private readonly record struct SnappedEnd(Vector2 Point, int Side, int Age);

    // A last-tick knot break can go straight to Stunned on a client.
    // BrokenAt survives into Cage, whose attack clock starts over at zero.
    private static int ReleaseAge(CrimsonSeamTailor boss) => boss.Phase switch
    {
        Act.Shatter => boss.Tick,
        Act.Stitch when boss.Open => boss.Tick - boss.BrokenAt,
        Act.Stunned when boss.Open => boss.Tick + boss.StitchEnd - boss.BrokenAt,
        _ => -1
    };

    // The shoulder takes up the weight first, then each cuff in turn.
    private static float Reattach(int tick, int i)
    {
        int start = TailorRules.Reattach + (2 - i) * 6;
        return Ramp(tick, start, start + 12);
    }

    // Pinch the right cuff's silk between the jaws a quarter of the way
    // along the steel. Opening the blades must never move the glint to a tip.
    private static Vector2 SnarePoint(Pose pose) =>
        Vector2.Lerp(pose.Left.Pin, (pose.Left.Tip + pose.Right.Tip) * .5f, .25f);

    private static void DrawSnareGlint(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 center, Pose pose, float fade)
    {
        if (boss.Phase != Act.Stitch || boss.Open) return;
        float bite = ClampThread(boss.Tick) * (1 - Ramp(boss.Tick, 58, 64));
        if (bite <= 0) return;
        Vector2 point = center + SnarePoint(pose);
        float angle = pose.Left.Angle;
        Flare(batch, point, 34 + 16 * bite, new Color(255, 141, 133, 0) * (bite * fade), angle);
        Fleck(batch, point, 5, 21, Ice * (bite * fade), angle);
    }

    // At the turn the tug runs down from above. At the end the weight
    // transfers in the opposite direction as each previous string gives way.
    private static float Strain(CrimsonSeamTailor boss, int i, int elapsed)
    {
        int tick = boss.Tick;
        if (boss.Phase == Act.Cross)
        {
            int catchAt = i switch { 2 => -25, 0 => -17, 3 => -12, _ => -5 };
            return Hold(tick, catchAt - 10, catchAt, -4, 8);
        }
        if (boss.Phase is Act.Curtain or Act.Shatter)
        {
            int t = boss.Phase == Act.Curtain ? tick - TailorRules.Weave : tick;
            float load = Ramp(t, -56, 0);
            return i == 3 ? .35f * load + .65f * Ramp(t, 10, 18) : .55f * load;
        }
        if (boss.Phase is (Act.Stitch or Act.Stunned) && elapsed >= 0)
        {
            if (i == 3)
                return Ramp(elapsed, 6, 18) * (boss.Phase == Act.Stunned ? 1 - Reattach(tick, 2) : 1);
            if (boss.Phase == Act.Stunned)
                return Reattach(tick, i) * (1 - Ramp(tick, TailorRules.Reattach + 18, TailorRules.StunDuration));
        }
        return 0;
    }

    private static Vector2 CuffPin(Blade arm, int side)
    {
        Vector2 hand = arm.Glove(side);
        return hand + (arm.Joint - hand).SafeNormalize(Vector2.UnitY) * 8;
    }

    // Only the live costume has strings. Sample the current pauldrons and cuffs
    // directly so neither a teleport nor a skipped draw can stretch a string
    // between two positions of the doll.
    private static int DrawStrings(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 center,
        Vector2 collar, float shoulders, Pose pose, float fade, Span<SnappedEnd> ends)
    {
        int tick = boss.Tick;
        int elapsed = ReleaseAge(boss);
        int phaseTick = boss.Phase switch
        {
            Act.Shatter => tick + TailorRules.Weave,
            Act.Stunned => tick + boss.StitchEnd,
            _ => tick
        };
        // Hold the last filament and its glints against the fading coat.
        float light = boss.Phase == Act.Shatter ? MathF.Sqrt(fade) : fade;
        int snapped = 0;
        for (int i = 0; i < 4; i++)
        {
            // Right cuff, left cuff, right shoulder, last supporting shoulder.
            int side = i % 2 == 0 ? 1 : -1;
            bool cuff = i < 2;
            Vector2 loop = new(side * 25, -5);
            Vector2 pin = cuff ? center + CuffPin(side < 0 ? pose.Left : pose.Right, side)
                : collar + loop.RotatedBy(shoulders);
            int age = boss.Phase == Act.Shatter
                ? tick - (i switch { 0 => 0, 1 => 5, 2 => 11, _ => 19 })
                : i < 3 ? elapsed - i * 4 : -1;
            float gap = 0;
            if (boss.Phase == Act.Cage && cuff)
            {
                // Each climb tears free of the leading cuff. Both cuffs let
                // go for the crossed cuts, then return before the next cycle.
                TailorPattern pattern = boss.Pattern;
                int pass = (pattern.Cycle + i) % 2;
                int first = pattern.FirstCut + TailorRules.Warning - 1;
                int last = first + (pattern.Count - 1) * pattern.Step;
                age = pattern.Beat - (TailorRules.Dash + pass * TailorPattern.Return);
                if (pattern.Beat >= first - 8)
                {
                    age = pattern.Beat - (first - 8 + 5 * i);
                    gap = 1 - Ramp(pattern.Beat, last + 4 + i * 6, last + 22 + i * 6);
                }
                else gap = 1 - Ramp(age, 22, 43);
            }
            if (age >= 0)
            {
                if (age < 14)
                {
                    if (boss.Phase == Act.Shatter)
                    {
                        // The released sleeve and falling body can no longer
                        // drag the glints or the recoiling end down with them.
                        Suspension cut = Suspend(tick - age);
                        pin = cuff ? center + CuffPin(side < 0 ? cut.Left : cut.Right, side)
                            : center + cut.Waist + (Collar - Waist).RotatedBy(cut.Lean)
                                + loop.RotatedBy(cut.Lean + cut.Turn);
                    }
                    ends[snapped++] = new SnappedEnd(pin, side, age);
                    // Show a gap on the very frame the cuff flashes.
                    gap = (age + .5f) / 14f;
                }
                else
                {
                    if (boss.Phase == Act.Stunned) gap = 1 - Reattach(tick, i);
                    else if (boss.Phase != Act.Cage) continue;
                    if (gap >= 1) continue;
                }
            }
            else gap = 0;

            float pull = side < 0 ? pose.Pull.Left : pose.Pull.Right;
            float cross = cuff ? pose.Pull.Cross : 0;
            float taut = cuff ? .42f * pull + .58f * cross : pull;
            float strain = Strain(boss, i, elapsed);
            float caught = 0;
            if (i == 0 && boss.Phase == Act.Stitch)
            {
                // Interrupt the catch at the actual break frame. The free end
                // slips out of the jaws as it recoils, even on an early clear.
                int beat = boss.Open ? boss.BrokenAt : tick;
                caught = Snare(beat) * (1 - Ramp(elapsed, 0, 11));
                strain = Math.Max(strain, caught * (.5f + .5f * ClampThread(beat)));
            }
            DrawFilament(batch, center, pin, phaseTick, side, cuff, MathHelper.Lerp(taut, 1, strain),
                cross, pose.Pull.Drag, gap, light, strain, caught, caught > 0 ? center + SnarePoint(pose) : default);
        }
        return snapped;
    }

    private static void DrawFilament(SpriteBatch batch, Vector2 center, Vector2 pin, int tick,
        int side, bool cuff, float taut, float cross, float drag, float gap, float light,
        float strain, float caught, Vector2 contact)
    {
        float phase = tick * (cuff ? .047f : .036f) + side * 1.3f + (cuff ? 2 : 0);
        float spread = cuff ? MathHelper.Lerp(161, -126, cross) : 53;
        Vector2 top = center + new Vector2(side * spread + drag + 14 * MathF.Sin(phase * .6f), -570);
        Color silk = Color.Lerp(new Color(143, 119, 186, 200), new Color(213, 205, 246, 226), taut);
        float width = (cuff ? 1.44f : 1.73f) + .52f * taut + .36f * strain;

        Vector2 Free(float u)
        {
            Vector2 p = Vector2.Lerp(pin, top, u);
            float bend = u * (1 - u);
            // Let the cuffs bow apart before the two lines pass one another
            // over the mask, including on a cut aimed straight up or down.
            p.X += side * cross * 390 * bend * (1 - u);
            p.X += (1 - taut) * bend * (39 * MathF.Sin(phase - u * 5) + 22 * side);
            if (strain > 0)
                p.X += strain * bend * (10 * MathF.Sin(phase - 9 * u) + 5 * MathF.Sin(tick * 1.42f + 27 * u));
            p.X += side * gap * (1 - u) * 87 * MathF.Sin(phase + 12 * u);
            return p;
        }

        const int pieces = 20;
        const float hook = 3f / pieces;
        Vector2 deflection = caught > 0 ? (contact - Free(hook)) * caught : Vector2.Zero;
        Vector2 Point(float u)
        {
            Vector2 p = Free(u);
            if (caught <= 0) return p;
            // Sample the contact itself, with the short end bowed clear of
            // the handle and the long end pulled back into the upper rigging.
            if (u > hook) return p + deflection * ((1 - u) / (1 - hook));
            float t = u / hook;
            return p + deflection * t + Vector2.UnitX * (caught * 73 * t * (1 - t));
        }

        // Follow the two woven strands continuously along the beam texture.
        // Keep both ends of every segment inside its opaque length.
        Vector2 a = Point(gap), fiberStart = a;
        if (gap > 0)
            Fleck(batch, a, 5, 15, new Color(231, 191, 255, 0) * (light * (1 - gap)), side * .4f);
        for (int j = 1; j <= pieces; ++j)
        {
            float u = j / (float)pieces;
            if (u <= gap) continue;
            Vector2 b = Point(u);
            float glint = Math.Max(0, MathF.Sin(phase * 1.8f - 12 * u));
            glint *= glint;
            Color tint = Color.Lerp(silk, new Color(229, 94, 146, 180), .53f * glint * glint);
            float weight = light * (.65f + .26f * taut) * (1 - Ramp(j, 2, pieces + 1));
            Rectangle slice = new(28 + (j - 1) * 10, 0, 10, 64);
            void Stroke(Vector2 from, Vector2 to, Color color, float size)
            {
                Vector2 span = to - from;
                batch.Draw(silkBeam.Value, (from + to) * .5f, slice, color, span.ToRotation(), new Vector2(5, 32),
                    new Vector2((span.Length() + .06f) / 10, size / 16), SpriteEffects.None, 0);
            }
            Stroke(a, b, tint * weight, width);
            if (strain > 0 && j <= 8)
            {
                float twist = MathF.Sin(phase * 7 + 20 * u);
                float shine = weight * strain * (1 - Ramp(j, 3, 9));
                Color fiber = Color.Lerp(Ice, new Color(255, 94, 132, 0), .5f + .5f * twist);
                Vector2 fiberEnd = b + Vector2.UnitX * (2.8f * twist * (u == hook ? 1 - caught : 1));
                Stroke(fiberStart, fiberEnd, fiber * (.5f * shine), width * .55f);
                fiberStart = fiberEnd;
            }
            a = b;
        }
    }

    private static void DrawSnaps(SpriteBatch batch, ReadOnlySpan<SnappedEnd> ends, float fade)
    {
        foreach (SnappedEnd end in ends)
        {
            float t = end.Age / 14f;
            float light = (1 - t) * MathF.Sqrt(fade);
            Vector2 point = end.Point - Vector2.UnitY * 6;
            Flare(batch, point, 71 - 44 * t, new Color(255, 158, 122, 0) * (light * light), .4f * end.Side);
            for (int i = -1; i <= 1; ++i)
            {
                Vector2 burst = new(end.Side * (13 + 26 * i), -64 + i * i * 33);
                Vector2 shard = point + burst * t + Vector2.UnitY * (48 * t * t);
                Color tint = i == 1 ? new Color(224, 92, 162, 0) : new Color(225, 204, 255, 0);
                Fleck(batch, shard, 4 + 5 * light, 12 + 12 * light, tint * light, end.Side * (.4f + i + 2 * t));
            }
        }
    }
}
