using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverHoldout
{
    private static readonly Color Cyan = new(74, 217, 252, 0);
    private static readonly Color Gold = new(255, 185, 66, 0);

    private static readonly Color WhiteHot = new(255, 247, 219, 0);

    private void DrawSlash(ShearPose pose, float opacity)
    {
        int frame = ActionFrame;
        Vector2 center = Owner.MountedCenter;
        if (!Combo)
        {
            DrawSweep(center, false, frame - FirstSlashFrame, opacity);
            DrawSweep(center, true, frame - SecondSlashFrame, opacity);
            return;
        }

        DrawWind(center, opacity);
        float load = Ease(frame, 7, CutFrame - 2);
        float light = load * opacity * (1 - Ease(frame, ComboFinalFrame, CutDuration - 1));
        if (light > 0)
        {
            float reach = MathHelper.Lerp(IdleReach, Reach, load);
            if (Vector2.DistanceSquared(pose.Front.Tip, pose.Back.Tip) < 1)
                DrawEdge(pose.Front, center, reach, WhiteHot, light);
            else
            {
                DrawEdge(pose.Front, center, reach, Cyan, light);
                DrawEdge(pose.Back, center, reach, Gold, light);
            }
        }
        if (frame < CutFrame) return;

        if (Flurry)
        {
            // Bank the four glancing cuts across the aim, with one lingering afterimage.
            for (int beat = Math.Max(0, Beat - 1); beat <= Beat; beat++)
            {
                int elapsed = frame - CutFrame - beat * ComboInterval;
                Vector2 cross = center + Aim * (270 + beat * 73);
                Vector2 stroke = Aim.RotatedBy(Facing * Stroke(beat));
                Vector2 head = cross + stroke * (136 + elapsed * 29);
                Color color = (beat % 2 == 0 ? Cyan : Gold) * (opacity * (1 - elapsed * .28f));
                Meteor(cross - stroke * 216, head, color, 28);
                Glint(cross, color, .51f - .09f * elapsed);
            }
            DrawCrescent(center, Beat % 2 != 0, BeatAge, opacity * .6f);
            return;
        }

        int age = frame - ComboFinalFrame;
        float fade = 1 - Ease(age, 0, ReturnFrames - 1);
        DrawCrescent(center, false, age, opacity);
        DrawCrescent(center, true, age, opacity);
        Glint(pose.Front.Tip, WhiteHot * (opacity * fade), .83f);
        DrawBreakOfDay(center + Aim * Reach, age, opacity * fade);
    }

    private void DrawSweep(Vector2 center, bool back, int age, float opacity)
    {
        if (age is < -2 or > 7) return;
        Color tint = back ? Gold : Cyan;
        float weight = Ease(age, -3, 0) * (1 - Ease(age, 1, 6)) * opacity;
        if (weight > 0)
        {
            // Re-sample the swing, not the player's movement history. The wakes always
            // end at the current physical tip even when the player dashes or inverts.
            BladePose blade = AtHand(ActionFrame, back, out _);
            Vector2 head = blade.Tip, previous = head, inner = head, outer = head;
            for (int i = 1; i <= 40; i++)
            {
                float t = i / 40f;
                BladePose echo = AtHand(ActionFrame - 3.2f * t, back, out _);
                if (i is 9 or 22)
                    DrawBlade(echo, back, tint * (.23f * (1 - t) * weight));
                float edge = 1 - t;
                Vector2 normal = echo.Angle.ToRotationVector2();
                Vector2 fold = echo.Tip - normal * (MathF.Sin(t * 3.5f) * (14 + 26 * t));
                Vector2 wisp = echo.Tip + normal * (t * (74 - 70 * t));
                Feather(previous, echo.Tip, tint * (weight * edge * .57f), 6 + 37 * edge);
                Feather(previous, echo.Tip, WhiteHot * (weight * edge * edge), 6 + 8 * edge);
                Feather(inner, fold, tint * (weight * edge * MathF.Sin(t * MathHelper.Pi) * .7f), 8);
                if (i < 26)
                    Feather(outer, wisp, tint * (weight * .52f * MathF.Sin(t * 4.83f)), 6);
                inner = fold;
                outer = wisp;
                previous = echo.Tip;
            }
            Glint(head, tint * weight, .47f);
            if (age is >= -1 and <= 1)
                DrawEdge(blade, center, age == 0 ? Reach : 392, tint, weight * .77f);
        }
        if (age >= 0) DrawCrescent(center, back, age, opacity);
    }

    // A stack of overlapping soft brush dabs has no square segment ends to double
    // up at the inside of a bend. Scale each footprint to the local arc length.
    private static void Feather(Vector2 from, Vector2 to, Color color, float width)
    {
        Vector2 delta = to - from;
        float span = delta.Length();
        if (span < .5f || !ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D brush)) return;
        Main.EntitySpriteDraw(brush, (from + to) * .5f - Main.screenPosition, null, color * .64f,
            delta.ToRotation(), brush.Size() * .5f, new Vector2(span * 6.4f, width) / brush.Size(),
            SpriteEffects.None);
    }

    // Feather the prolongation along the actual edge. The tip terminates on the damage
    // circle. There is no opaque backing, and no solid segment over the steel.
    private static void DrawEdge(BladePose blade, Vector2 center, float radius, Color tint, float light)
    {
        Vector2 root = blade.Tip;
        Vector2 along = blade.Angle.ToRotationVector2();
        float projection = Vector2.Dot(root - center, along);
        float remaining = radius * radius - Vector2.DistanceSquared(root, center);
        if (remaining <= 0) return;
        Vector2 end = root + along * (MathF.Sqrt(remaining + projection * projection) - projection);
        Meteor(end, root, tint * (.81f * light), 22);
        Meteor(end, Vector2.Lerp(root, end, .08f), WhiteHot * (.64f * light), 6);
        Glint(end, tint * light, .31f);
    }

    // The thin leading contour spans the true 140 degree sector on the contact tick.
    // Each trailing strand breaks inward at a different rate, like a cut silk fibre.
    private void DrawCrescent(Vector2 center, bool back, int age, float opacity)
    {
        float travel = Ease(age, 0, 8);
        float sign = Facing * (back ? -1 : 1);
        Color hue = back ? Gold : Cyan;
        float light = opacity * (1 - travel);
        float start = MathHelper.Lerp(-HalfAngle, HalfAngle * .75f, travel);
        float end = HalfAngle;
        const int segments = 36;
        Vector2 last = center + Aim.RotatedBy(start * sign) * Reach;
        Vector2 inner = last;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float taper = MathF.Sin(t * MathHelper.Pi);
            Vector2 ray = Aim.RotatedBy(MathHelper.Lerp(start, end, t) * sign);
            float radius = Reach - travel * (1 - t) * 82;
            Vector2 next = center + ray * radius;
            Vector2 trailing = next - ray * (taper * (12 + 20 * travel + 13 * (1 - t)));
            float power = light * taper * (.46f + .76f * t);
            Feather(last, next, hue * (.61f * power), 8 + 31 * taper);
            Feather(last, next, Color.Lerp(hue, WhiteHot, t) * power, 5 + 7 * taper);
            if (t < .72f)
                Feather(inner, trailing, hue * (power * .55f), 11);
            if (i % 5 == 2)
            {
                Vector2 tangent = ray.RotatedBy(sign * MathHelper.PiOver2);
                Vector2 spark = trailing - ray * ((14 + i % 7 * 5) * (1 + travel));
                Meteor(spark - tangent * (24 + i), spark, hue * power, 11);
                if (i % 2 == 0) Glint(spark, hue * power, .14f);
            }
            inner = trailing;
            last = next;
        }
    }


    private void DrawWind(Vector2 center, float opacity)
    {
        int age = DawnAge;
        float load = Ease(age, 0, CutFrame);
        float split = Ease(age, ComboFinalFrame - 1, ComboFinalFrame + 2);
        opacity *= load * (1 - Ease(age, ComboFinalFrame + 1, CutDuration - 1));
        Vector2 normal = new Vector2(-Aim.Y, Aim.X) * Facing;
        for (int side = -1; side <= 1; side += 2)
        {
            // Only the owner measures actual lunge travel. Keep these short feedback
            // trails out of a stationary cut or a blocked launch.
            if (Combo && lungeTravel > 0 && age <= CutFrame)
            {
                Vector2 wake = center + normal * side * 24;
                Vector2 start = wake - Aim * (float)lungeTravel + normal * side * 32;
                Meteor(start, wake, (side < 0 ? Cyan : Gold) * (.8f * opacity), 47);
            }
            // Continue the slow cloud banks of DawnweaverSky along the aim. Leave
            // the center clear as the two banks separate on the final beat.
            Vector2 bank = center + Aim * (232 + age * 5 + side * 42) +
                normal * side * (284 - load * 110 + split * 158);
            if (ModVfxAssets.TryGet(wind, out Texture2D cloud))
            {
                Main.EntitySpriteDraw(cloud, bank - Main.screenPosition, null, Cyan * (.18f * opacity),
                    Aim.ToRotation() + side * Facing * (.26f - .015f * age), cloud.Size() / 2,
                    new Vector2(714, 266) / cloud.Size(),
                    side < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
            }

            // Short counter-flowing flecks travel much faster than the clouds.
            for (int i = 0; i < 6; i++)
            {
                float t = (i * .38197f + age * (.054f + .009f * (i % 3)) + side * .13f + 1) % 1;
                Vector2 head = center + Aim * (610 - t * 630) + normal * side *
                    (85 + i * 34 + split * 160 + 32 * MathF.Sin(i + t * 5));
                Color tint = (i % 2 == 0 ? Cyan : Gold) * (MathF.Sin(t * MathHelper.Pi) * opacity * .79f);
                Meteor(head + Aim * (48 + 9 * i), head, tint, 16);
                if (i % 3 == 0)
                    Glint(head, tint, .2f);
            }
        }
    }

    private void DrawBreakOfDay(Vector2 tip, int age, float opacity)
    {
        float travel = 1 - MathF.Pow(1 - age / (ReturnFrames - 1f), 2);
        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D ring))
        {
            for (int echo = 0; echo <= 1 && echo <= age; echo++)
            {
                float t = (age - echo + 1) / (float)ReturnFrames;
                float diameter = 90 + 854 * (2 - t) * t;
                Main.EntitySpriteDraw(ring, tip - Main.screenPosition, null,
                    (echo == 0 ? Cyan : Gold) * (.43f * opacity), 0, ring.Size() / 2,
                    new Vector2(diameter, diameter * (.38f + .23f * t)) / ring.Size(), SpriteEffects.None);
            }
        }

        // The reflection stays level with the world even for an overhead cut.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shore = tip + Vector2.UnitX * side * (382 + 174 * travel);
            Meteor(shore, tip, Gold * opacity, 18);
            for (int i = 0; i < 7; i++)
            {
                float angle = side * (i * .43f + .21f) + MathHelper.PiOver2;
                Vector2 ray = angle.ToRotationVector2();
                Vector2 head = tip + ray * (36 + (168 + 51 * MathF.Cos(i * 4)) * travel);
                Color light = (i % 3 == 0 ? Cyan : Gold) * (.85f * opacity);
                Meteor(head - ray * (24 + 64 * travel), head, light, 24);
                Glint(head, light, .21f);
            }
        }
        Glint(tip, new Color(255, 220, 116, 0) * opacity, 1.18f - .62f * travel);
    }

    private static void Meteor(Vector2 tail, Vector2 head, Color color, float width)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak))
            return;
        Vector2 delta = head - tail;
        Main.EntitySpriteDraw(streak, head - Main.screenPosition, null, color, delta.ToRotation(),
            new Vector2(streak.Width * .9f, streak.Height * .5f),
            new Vector2(delta.Length(), width) / streak.Size(), SpriteEffects.None);
    }
}
