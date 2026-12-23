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

    private void DrawSlash(Vector2 hand, ShearPose pose, float opacity)
    {
        int frame = ActionFrame;
        int age = frame - ImpactFrame;
        Vector2 center = Owner.MountedCenter;
        if (DawnAge >= 0)
            DrawWind(center, opacity);

        // The brightest end of the moving highlight runs from rivet to tip during opening.
        if (pose.Spread > 0)
        {
            float light = Ease(frame, 2, CutFrame - 3) * opacity;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 tip = pose.Tip(side * Facing);
                Color tint = (side < 0 ? Cyan : Gold) * light;
                Meteor(pose.Hinge, tip, tint * .57f, 82);
                Glint(tip, tint * .8f, .34f);
            }
        }
        if (frame < CutFrame - 1 || age >= (Combo ? ReturnFrames - 1 : 8))
            return;

        // Sample both moving blades on the way into a hit. A single frame separates
        // combo beats, so do not leave opaque copies on the rebound tick.
        if (frame < CutFrame || Flurry && BeatAge == 0 || age == 0)
        {
            for (int i = 1; i <= 2; i++)
            {
                float t = frame - i * (Combo && frame > CutFrame ? .43f : .78f);
                Vector2 tip = center + Aim.RotatedBy(Facing * Swing(t)) * CutReach(t);
                float light = (3 - i) * opacity * .076f;
                DrawBlades(Pose(hand, tip, Opening(t)), Cyan * light, Gold * light);
            }
        }
        if (frame < CutFrame)
            return;

        float fade = Flurry ? 1f - BeatAge * .7f : 1 - Ease(age, 0, Combo ? ReturnFrames - 1 : 8);
        float strength = Flurry ? .47f + Beat * .07f : Combo ? 1f : .74f;
        for (int side = -1; side <= 1; side += 2)
            DrawWave(center, side, fade, opacity * strength);

        if (Flurry)
        {
            // One oblique streak crosses the previous stroke. Alternate the bank that
            // throws it and move their intersection out toward the precision band.
            for (int beat = Math.Max(0, Beat - 1); beat <= Beat; beat++)
            {
                int elapsed = frame - CutFrame - beat * ComboInterval;
                float sign = (beat % 2 == 0 ? -1 : 1) * Facing;
                Vector2 crossing = center + Aim * (292 + beat * 70);
                Vector2 stroke = Aim.RotatedBy(sign * .89f);
                Vector2 head = crossing + stroke * (158 + elapsed * 43);
                Color color = (beat % 2 == 0 ? Cyan : Gold) * (opacity * (1 - elapsed * .27f));
                Meteor(crossing - stroke * 295, head, color, 61);
                Silk(crossing - stroke * 176, head, color * .86f, 13);
                Glint(head, color, .49f);
            }
        }
        else if (Combo)
            DrawBreakOfDay(center + Aim * Reach, age, opacity * fade);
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
                Main.EntitySpriteDraw(cloud, bank - Main.screenPosition, null, Cyan * (.38f * opacity),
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

    private void DrawWave(Vector2 center, int side, float fade, float strength)
    {
        // The leading edge reaches the full damage sector at contact. Contract the
        // tails toward the aim as they fade. Two curved strips leave the interior open.
        float start = HalfAngle * side * Facing * fade;
        int steps = Math.Max(3, (int)MathF.Ceiling(Math.Abs(start) * Reach / 23));
        Vector2 last = center + Aim.RotatedBy(start) * Reach;
        Color hue = side < 0 ? Cyan : Gold;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            float taper = MathF.Sin(t * MathHelper.Pi);
            Vector2 next = center + Aim.RotatedBy(start * (1 - t)) * Reach;
            float light = strength * fade * (.16f + .84f * taper);
            Silk(last, next, hue * (.52f * light), 28 + 88 * taper);
            Silk(last, next, Color.Lerp(hue, new Color(255, 244, 176, 0), t) * light, 6 + 12 * taper);
            last = next;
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
                    (echo == 0 ? Cyan : Gold) * (.67f * opacity), 0, ring.Size() / 2,
                    new Vector2(diameter, diameter * (.38f + .23f * t)) / ring.Size(), SpriteEffects.None);
            }
        }

        // The reflection stays level with the world even for an overhead cut.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shore = tip + Vector2.UnitX * side * (382 + 174 * travel);
            Meteor(shore, tip, Gold * opacity, 48);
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
        Glint(tip, new Color(255, 220, 116, 0) * opacity, 1.65f - .8f * travel);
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
