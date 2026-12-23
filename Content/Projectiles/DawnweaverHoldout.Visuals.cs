using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverHoldout
{
    private const int ReturnFrames = CutDuration - ComboFinalFrame;
    private const float IdleReach = 208f;
    private static Asset<Texture2D> openShears, threadedNeedle;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        openShears = ModContent.Request<Texture2D>(Texture + "_Open");
        threadedNeedle = ModContent.Request<Texture2D>("FracturedRefrain/Content/Projectiles/DawnweaverNeedle");
    }

    public override void Unload() => openShears = threadedNeedle = null;

    private float Facing => Owner.direction * Owner.gravDir;
    private bool Flurry => Combo && ActionFrame >= CutFrame && ActionFrame < ComboFinalFrame;
    private int BeatAge => (ActionFrame - CutFrame) % ComboInterval;
    private int ImpactFrame => Combo ? ComboFinalFrame : CutFrame;

    // One angle drives both the arm and blade. Hold the impact pose for two more frames
    // before carrying the wrist through the cut and easing back to the resting position.
    private Vector2 BladeDirection => Cutting ? Aim.RotatedBy(Facing * Swing(ActionFrame)) : Aim;

    private static float Ease(float t, float from, float to) => MathHelper.SmoothStep(0, 1, (t - from) / (to - from));

    private static float Release(float frame)
    {
        float t = MathHelper.Clamp((frame - CutFrame + 3) / 3f, 0, 1);
        return t * t;
    }

    private static float Reopen(float frame)
    {
        // One beat is a closed hit, a short backswing, then the next closed hit.
        float phase = (frame - CutFrame) % ComboInterval / ComboInterval;
        return 1 - Math.Abs(2 * phase - 1);
    }

    private static float BackSwing(int beat) => HalfAngle * (beat % 2 == 0 ? 1 : -1) *
        (CutFrame + (beat + 1) * ComboInterval == ComboFinalFrame ? .6f : .32f);

    private float Swing(float frame)
    {
        if (Combo && frame >= CutFrame)
        {
            if (frame < ComboFinalFrame)
                return BackSwing((int)(frame - CutFrame) / ComboInterval) * Reopen(frame);
            float age = frame - ComboFinalFrame;
            return HalfAngle * .36f * Ease(age, 1, 3) * (1 - Ease(age, 3, ReturnFrames - 1));
        }
        float lift = -HalfAngle * Ease(frame, 0, CutFrame - 4) * (1 - Release(frame));
        float follow = HalfAngle * .62f * Ease(frame, CutFrame + 2, CutFrame + 6) *
            (1 - Ease(frame, CutFrame + 6, CutDuration - 1));
        return lift + follow;
    }

    private float CutReach(float frame)
    {
        if (Combo && frame >= CutFrame)
        {
            if (frame < ComboFinalFrame)
                return Reach * (1f - .065f * Reopen(frame));
            return MathHelper.Lerp(Reach, IdleReach, Ease(frame, ComboFinalFrame + 1, CutDuration - 1));
        }
        float load = .92f * Ease(frame, 0, CutFrame - 3) + .08f * Release(frame);
        return MathHelper.Lerp(IdleReach, Reach, load * (1 - Ease(frame, CutFrame + 2, CutDuration - 1)));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        float opacity = Projectile.owner == Main.myPlayer ? 1f : .32f;
        int frame = ActionFrame;
        float reach = Cutting ? CutReach(frame) : IdleReach;
        Vector2 direction = BladeDirection;
        Vector2 hand = Owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full,
            direction.ToRotation() - MathHelper.PiOver2);
        if (Owner.gravDir < 0)
            hand.Y = Owner.Bottom.Y + Owner.position.Y - hand.Y;
        hand.Y += Owner.gfxOffY;
        Vector2 tip = Owner.MountedCenter + direction * reach;

        if (Cutting)
            DrawSlash(hand, reach, opacity);
        if (ReturnAge >= 0 && returnCount > 1)
        {
            DrawThreads(returnPath[0], opacity, ReturnAge);
            if (Combo)
                DrawReturn(opacity);
        }
        else if (stitchCount > 0)
            DrawThreads(hand, opacity);

        bool open = (Cutting && frame >= 3 && frame < CutFrame) || (Flurry && BeatAge > 0);
        DrawBlades(hand, tip, open, Color.White * (opacity * (Cutting ? .88f : 1f)));
        if (Precision)
            Glint(tip, new Color(255, 202, 38, 0) * opacity, .52f);
        if (Flurry && BeatAge == 0)
        {
            Silk(hand, tip, new Color(255, 146, 83, 0) * (.34f * opacity), 18f);
            Glint(tip, new Color(255, 186, 75, 0) * opacity, .46f);
        }
        if (Cutting && frame >= ImpactFrame && frame < ImpactFrame + 6)
        {
            float flash = 1 - Ease(frame, ImpactFrame, ImpactFrame + (Combo ? ReturnFrames - 1 : 6));
            Silk(hand, tip, new Color(255, 191, 85, 0) * (flash * opacity * .78f), 40);
            Glint(tip, new Color(255, 233, 158, 0) * (flash * opacity), .8f);
        }

        if (!Cutting && !Sewing && threadedNeedle.IsLoaded)
        {
            Vector2 side = new Vector2(-Aim.Y, Aim.X) * Facing;
            Vector2 needleTip = hand + (Aim * .6f + side * .21f) * IdleReach;
            DawnweaverNeedle.DrawNeedle(threadedNeedle.Value, needleTip, Aim.ToRotation(), 1.08f, opacity);
        }
        return false;
    }

    private void DrawBlades(Vector2 hand, Vector2 tip, bool open, Color tint)
    {
        // Match the midpoint of the finger loops on each crop to the actual hand. Scale
        // along the hand-to-tip vector so the point meets the collision reach even on mounts.
        open &= openShears.IsLoaded;
        Texture2D blades = open ? openShears.Value : TextureAssets.Projectile[Type].Value;
        Vector2 grip = open ? new(19, 98) : new(17, 90);
        Vector2 axis = (open ? new Vector2(125, 5) : new Vector2(126, 0)) - grip;
        if (Facing < 0)
            grip.Y = blades.Height - grip.Y;
        Vector2 span = tip - hand;
        Main.EntitySpriteDraw(blades, hand - Main.screenPosition, null, tint,
            span.ToRotation() - Facing * axis.ToRotation(), grip, span.Length() / axis.Length(),
            Facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);
    }

    private void DrawSlash(Vector2 hand, float reach, float opacity)
    {
        Vector2 center = Owner.MountedCenter;
        if (Flurry)
        {
            int beat = (ActionFrame - CutFrame) / ComboInterval;
            float stroke = Facing * (beat == 0 ? -HalfAngle : BackSwing(beat - 1));
            float energy = opacity * (BeatAge == 0 ? .68f : .30f);
            DrawBlades(hand, center + Aim.RotatedBy(stroke * .64f) * (Reach * .96f), true,
                new Color(144, 68, 253, 0) * (.28f * energy));
            DrawArc(center, stroke, 0, Reach, energy, .56f);
            return;
        }

        int age = ActionFrame - ImpactFrame;
        if (age <= -3 || age >= 8)
            return;
        float close = Release(ActionFrame);
        float fade = 1 - Ease(age, 1, Combo ? ReturnFrames - 1 : 8);
        if (age <= 4)
        {
            // Sample the same motion as the arm rather than drawing full-length copies
            // ahead of the blade. The afterimages move with the player through the lunge.
            for (int i = 1; i <= 3; i++)
            {
                float frame = Math.Min(ActionFrame, ImpactFrame) - i * (Combo ? .4f : .75f);
                Vector2 ghost = center + Aim.RotatedBy(Swing(frame) * Facing) * CutReach(frame);
                DrawBlades(hand, ghost, true, new Color(142, 86, 250, 0) *
                    ((4 - i) * .079f * opacity * close * (1 - Ease(age, 0, 5))));
            }
        }

        // Both strokes span the full damage sector on impact. Keep chords below 20 px
        // even at maximum reach, and shorten the mesh as the tails unwind.
        float follow = Ease(age, 0, Combo ? ReturnFrames - 1 : 7);
        float arc = HalfAngle * Facing;
        float radius = age <= 0 ? reach : Reach * (1 + .035f * follow);
        for (int side = -1; side <= 1; side += 2)
        {
            float start = arc * side * (1 - follow);
            float end = arc * side * (1 - close - follow * .65f);
            DrawArc(center, start, end, radius, opacity * fade * MathF.Sqrt(close), 1f);
        }
    }

    private void DrawArc(Vector2 center, float start, float end, float radius, float opacity, float scale)
    {
        int segments = Math.Max(4, (int)MathF.Ceiling(Math.Abs(end - start) * radius / 20f));
        Vector2 last = center + Aim.RotatedBy(start) * radius;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float width = MathF.Sin(t * MathHelper.Pi);
            Vector2 next = center + Aim.RotatedBy(MathHelper.Lerp(start, end, t)) * radius;
            float strength = opacity * (.25f + width * .75f);
            Silk(last, next, new Color(243, 66, 57, 0) * (.48f * strength), scale * (32 + 78 * width));
            Silk(last, next, new Color(255, 179, 68, 0) * strength, scale * (7 + 14 * width));
            last = next;
        }
    }

    private void DrawThreads(Vector2 origin, float opacity, int age = -1)
    {
        bool snapped = age >= 0;
        int count = snapped ? returnCount - 1 : stitchCount;
        int collapse = Combo ? ReturnFrames - 1 : 6;
        if (snapped && age >= collapse)
            return;

        // One span per consecutive subject. Repeated hits fan out into separate strands,
        // while A -> B -> A still bends at all three corners of the damage path.
        for (int i = 0; i < count;)
        {
            Vector2 knot = snapped ? returnPath[i + 1] : StitchPoint(i);
            int end = i + 1;
            bool gold = !snapped && IsPrecision(i);
            while (end < count && (snapped ? returnPath[end + 1] == knot : StitchRoot(end) == StitchRoot(i)))
            {
                gold |= !snapped && IsPrecision(end);
                end++;
            }
            Vector2 normal = (knot - origin).SafeNormalize(Aim).RotatedBy(MathHelper.PiOver2);
            for (int j = i; j < end; j++)
            {
                float lane = j - i - (end - i - 1) * .5f;
                float tension = snapped ? 1f : Flurry ? 1 - .4f * BeatAge :
                    Cutting ? Ease(ActionFrame, 1 + j * 3, 9 + j * 3) : 0f;
                Vector2 pin = knot + normal * (lane * 10f);
                float bend = lane * 38 + 10 * MathF.Sin(Main.GlobalTimeWrappedHourly * 3 + j * 1.8f);
                float spread = MathHelper.Lerp(1f, .38f, tension);
                float fade = snapped ? 1 - Ease(age, 0, collapse) : 1;
                if (snapped)
                    spread += Ease(age, 0, Combo ? 2 : 4) * 1.4f;
                Color silk = gold ? new Color(255, 192, 41, 0) : new Color(255, 69, 110, 0);
                silk = Color.Lerp(silk, new Color(255, 228, 140, 0), tension * .9f);
                DrawStrand(origin, pin, normal * (bend * spread), silk * (opacity * fade),
                    snapped ? 1 - Ease(age, 1, collapse) : 1, tension);
                if (snapped)
                    Burst(pin, j, age, count, opacity);
                else
                {
                    Vector2 d = new(3, -6);
                    Silk(pin - d, pin + d, new Color(61, 21, 61) * opacity, 14);
                    Silk(pin - d, pin + d, (gold ? Color.Gold : Color.FloralWhite) * opacity, 8);
                    Glint(pin, silk * (gold ? 1f : tension), .14f + tension * .14f);
                    if (Flurry)
                    {
                        // A single small crosscut per live stitch. Save the radial burst for the finish.
                        float angle = BackSwing((ActionFrame - CutFrame) / ComboInterval);
                        Vector2 spark = normal.RotatedBy(angle) * (18f + 9f * BeatAge);
                        Silk(pin - spark, pin + spark, silk * (BeatAge == 0 ? .77f : .22f), 10f);
                    }
                }
            }
            origin = knot;
            i = end;
        }
    }

    private static void DrawStrand(Vector2 start, Vector2 end, Vector2 bow, Color color, float extent, float tension)
    {
        if (extent <= 0)
            return;
        Vector2 last = start;
        const int steps = 12;
        for (int i = 1; i <= steps; i++)
        {
            float t = extent * i / steps;
            Vector2 next = Vector2.Lerp(start, end, t) + bow * (4 * t * (1 - t));
            float pulse = Math.Max(0, 1 - Math.Abs(t - tension) * 5f) * tension;
            Silk(last, next, color * (.68f + .28f * pulse), 5 + 3 * tension + 6 * pulse);
            last = next;
        }
        if (extent < 1)
            Glint(last, color, .27f);
    }

    private static void Burst(Vector2 point, int index, int age, int count, float opacity)
    {
        float power = .44f + .18f * count;
        float progress = MathHelper.Clamp(age / (count == Capacity ? ReturnFrames - 1f : 6f), 0f, 1f);
        if (progress >= 1)
            return;
        float flash = opacity * power * (1 - progress);
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            Main.EntitySpriteDraw(bloom, point - Main.screenPosition, null,
                new Color(248, 83, 56, 0) * (.58f * flash), 0f, bloom.Size() / 2f,
                (.41f + progress * .49f) * power, SpriteEffects.None);
        Glint(point, new Color(255, 231, 171, 0) * flash, (.53f - progress * .31f) * power);

        // Each puncture casts a different fan of tapered sparks, even on one shared knot.
        float travel = 1 - (1 - progress) * (1 - progress);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 2.4f + index * .81f;
            Vector2 axis = angle.ToRotationVector2();
            float distance = power * (60 + 28 * MathF.Cos(3 * angle));
            Vector2 head = point + axis * (9 + travel * distance);
            Vector2 tail = head - axis * (7 + 21 * (1 - progress));
            Color hue = i % 2 == 0 ? new Color(255, 174, 61, 0) : new Color(255, 91, 104, 0);
            Silk(tail, head, hue * flash, 8 * (1 - progress) + 2);
        }
    }

    private void DrawReturn(float opacity)
    {
        float length = 0;
        for (int i = 1; i < returnCount; i++)
            length += Vector2.Distance(returnPath[i - 1], returnPath[i]);
        float remaining = length * (1 - Ease(ReturnAge, 0, ReturnFrames - 1));
        for (int i = 1; i < returnCount; i++)
        {
            Vector2 start = returnPath[i - 1];
            Vector2 delta = returnPath[i] - start;
            float segment = delta.Length();
            if (segment < .01f)
                continue;
            Vector2 point = start + delta * Math.Min(remaining / segment, 1f);
            Color hue = ReturnAge < 1 ? new Color(255, 244, 217, 0) : new Color(255, 183, 78, 0);
            Silk(start, point, hue * opacity, 9f);
            if (remaining <= segment)
            {
                if (threadedNeedle.IsLoaded)
                    DawnweaverNeedle.DrawNeedle(threadedNeedle.Value, point, (-delta).ToRotation(), .63f, opacity);
                Glint(point, hue * opacity, .3f);
                break;
            }
            remaining -= segment;
        }
    }

    private static void Silk(Vector2 a, Vector2 b, Color color, float width)
    {
        Vector2 delta = b - a;
        if (delta.LengthSquared() < .01f || !ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam))
            return;
        // Crop the tapered ends so adjacent segments meet without dotted gaps.
        Rectangle slice = new(32, 0, beam.Width - 64, beam.Height);
        Main.EntitySpriteDraw(beam, a - Main.screenPosition, slice, color, delta.ToRotation(),
            new Vector2(0, beam.Height / 2f), new Vector2((delta.Length() + .5f) / slice.Width, width / beam.Height),
            SpriteEffects.None);
    }

    private static void Glint(Vector2 at, Color color, float scale)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            Main.EntitySpriteDraw(flare, at - Main.screenPosition, null, color, .25f, flare.Size() / 2,
                scale, SpriteEffects.None);
    }
}
