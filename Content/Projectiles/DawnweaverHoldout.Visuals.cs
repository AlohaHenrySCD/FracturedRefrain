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
    private static Asset<Texture2D> threadedNeedle, wind, lowerBlade;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        lowerBlade = ModContent.Request<Texture2D>(Texture + "_Lower");
        threadedNeedle = ModContent.Request<Texture2D>("FracturedRefrain/Content/Projectiles/DawnweaverNeedle");
        wind = ModContent.Request<Texture2D>("FracturedRefrain/Assets/VFX/vfx_vangogh_wind_streams");
    }

    public override void Unload() => threadedNeedle = wind = lowerBlade = null;

    private float Facing => Owner.direction * Owner.gravDir;
    private bool Flurry => Combo && ActionFrame >= CutFrame && ActionFrame < ComboFinalFrame;
    private int BeatAge => (ActionFrame - CutFrame) % ComboInterval;
    private int Beat => (ActionFrame - CutFrame) / ComboInterval;
    private static float Ease(float t, float from, float to) => MathHelper.SmoothStep(0, 1, (t - from) / (to - from));

    private static float Stroke(int beat) => beat switch
    {
        0 => -.58f,
        1 => .58f,
        2 => 0f,
        3 => -.93f,
        _ => 0f
    };

    // All offsets are measured from the aim in a right-facing, upright reference pose.
    // Each hand takes a long wind-up, drives through the aim on its own contact tick,
    // then follows through while the other hand takes the weight.
    private static float Sweep(float frame, bool back)
    {
        float t = frame - (back ? SecondSlashFrame : FirstSlashFrame);
        float guard = back ? .65f : .52f;
        float wind = back ? 2.42f : 2.16f;
        float arc = back ? 1.75f : 1.48f;
        float turn = guard + (wind - guard) * Ease(t, back ? -19 : -8, -3)
            - (wind + arc) * Ease(t, -3, 3)
            + arc * Ease(t, 3, back ? 9 : 11);
        // Shift the centre of the fast stroke onto the contact frame.
        turn += (wind - arc) * .5f * (Ease(t, 0, 3) - Ease(t, -3, 0));
        float recovery = back ? Ease(t, 4, 9) : Ease(t, 6, 13);
        return (back ? 1 : -1) * (turn + guard * recovery);
    }

    private static float ScissorAngle(float frame)
    {
        if (frame < CutFrame)
            return -.45f * Ease(frame, 0, 8) * (1 - Ease(frame, 8, CutFrame)) +
                Stroke(0) * Ease(frame, 10, CutFrame);
        if (frame >= ComboFinalFrame)
            return .36f * Ease(frame, ComboFinalFrame + 2, CutDuration - 1);
        int beat = (int)(frame - CutFrame) / ComboInterval;
        float t = (frame - CutFrame) / ComboInterval - beat;
        float rebound = beat switch { 0 => .22f, 1 => 1.15f, 2 => -1.85f, _ => -.32f };
        return MathHelper.Lerp(MathHelper.Lerp(Stroke(beat), Stroke(beat + 1), t), rebound,
            1 - Math.Abs(2 * t - 1));
    }

    private static float Opening(float frame)
    {
        if (frame < CutFrame)
            return (.25f + .62f * Ease(frame, 7, CutFrame - 3)) * (1 - Ease(frame, CutFrame - 2, CutFrame));
        if (frame >= ComboFinalFrame)
            return 0;
        float beat = (frame - CutFrame) / ComboInterval;
        return (.29f + .17f * (int)beat) * (1 - Math.Abs(2 * (beat - (int)beat) - 1));
    }

    private float Joined(float frame) => Combo
        ? Ease(frame, 2, 7) * (1 - Ease(frame, ComboFinalFrame + 2, CutDuration - 1)) : 0;

    private float HandAngle(float frame, bool back, bool arm)
    {
        float guard = back ? .65f : -.52f;
        if (Sewing)
            return back ? guard + .38f * Ease(frame, 0, 5) * (1 - Ease(frame, 5, 15)) :
                guard - .42f * Ease(frame, 0, 2) + .94f * Ease(frame, 2, ReleaseFrame)
                + .34f * Ease(frame, ReleaseFrame, 7) - .86f * Ease(frame, 7, SewDuration - 1);
        if (!Cutting) return guard;
        if (!Combo) return Sweep(frame, back);

        float drawn = guard * (1 + 1.45f * Ease(frame, 0, 2) * (1 - Ease(frame, 2, 7)));
        float open = Opening(frame);
        // The grip loops swing to the opposite side as the shears open.
        float offset = arm ? -.46f - .46f * open : open;
        return MathHelper.Lerp(drawn, ScissorAngle(frame) + (back ? offset : -offset), Joined(frame));
    }

    private float Arm(float frame, bool back) =>
        (Projectile.ai[0] + Facing * HandAngle(frame, back, true)) * Owner.gravDir - MathHelper.PiOver2;

    private void PoseArms()
    {
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Arm(ActionFrame, false));
        Owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, Arm(ActionFrame, true));
    }

    private static readonly Vector2 Rivet = new(131, 49);
    private static readonly Vector2 UpperGrip = new Vector2(50, 72) - Rivet;
    private static readonly Vector2 LowerGrip = new Vector2(50, 28) - Rivet;
    private static readonly Vector2 BladeAxis = new Vector2(667, 33) - Rivet;
    private static readonly float AxisTilt = BladeAxis.ToRotation();
    private static readonly float BladeLength = BladeAxis.Length();
    private const float BladeScale = (IdleReach - 16f) / 617f;

    private readonly record struct BladePose(Vector2 Pivot, float Angle)
    {
        public Vector2 Tip => Pivot + Angle.ToRotationVector2() * (BladeLength * BladeScale);
    }

    private readonly record struct ShearPose(BladePose Front, BladePose Back, float Flip)
    {
        public Vector2 Tip(float side) => side == -Flip ? Front.Tip : Back.Tip;
    }

    private BladePose AtHand(float frame, bool back, out Vector2 hand)
    {
        float arm = Arm(frame, back);
        hand = back ? Owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, arm)
            : Owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm);
        if (Owner.gravDir < 0)
            hand.Y = Owner.Bottom.Y + Owner.position.Y - hand.Y;
        hand.Y += Owner.gfxOffY;
        float angle = Projectile.ai[0] + Facing * HandAngle(frame, back, false);
        Vector2 grip = back ? LowerGrip : UpperGrip;
        grip.Y *= Facing;
        return new BladePose(hand - grip.RotatedBy(angle - Facing * AxisTilt) * BladeScale, angle);
    }

    private ShearPose CurrentPose(out Vector2 hand)
    {
        BladePose front = AtHand(ActionFrame, false, out hand);
        BladePose back = AtHand(ActionFrame, true, out _);
        // The two actual rivets meet before the first snap, then share a single axis.
        Vector2 axis = (front.Pivot + back.Pivot) * .5f;
        float latch = Joined(ActionFrame);
        return new ShearPose(new(Vector2.Lerp(front.Pivot, axis, latch), front.Angle),
            new(Vector2.Lerp(back.Pivot, axis, latch), back.Angle), Facing);
    }

    internal Vector2 ThreadAnchor => CurrentPose(out _).Front.Pivot;

    private void DrawBlade(BladePose pose, bool back, Color tint)
    {
        Texture2D blade = TextureAssets.Projectile[Type].Value;
        if (back && !ModVfxAssets.TryGet(lowerBlade, out blade))
            return;
        Vector2 origin = Facing < 0 ? new Vector2(Rivet.X, blade.Height - Rivet.Y) : Rivet;
        Main.EntitySpriteDraw(blade, pose.Pivot - Main.screenPosition, null, tint,
            pose.Angle - Facing * AxisTilt, origin, BladeScale,
            Facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        float opacity = Projectile.owner == Main.myPlayer ? 1f : .32f;
        int frame = ActionFrame;
        ShearPose pose = CurrentPose(out _);
        if (Cutting)
            DrawSlash(pose, opacity);
        if (ReturnAge >= 0 && returnCount > 1)
        {
            DrawThreads(returnPath[0], opacity, ReturnAge);
            DrawReturn(opacity);
        }
        else if (stitchCount > 0)
            DrawThreads(pose.Front.Pivot, opacity);

        DrawBlade(pose.Back, true, Color.White * opacity);
        DrawBlade(pose.Front, false, Color.White * opacity);
        if (Combo)
        {
            float click = 1 - Ease(Math.Abs(frame - 7), 0, 3);
            Glint(pose.Front.Pivot, Gold * (.82f * opacity), .18f + .39f * click);
        }
        if (Precision || Flurry && BeatAge == 0)
        {
            Glint(pose.Front.Tip, Gold * opacity, .46f);
            if (Vector2.DistanceSquared(pose.Front.Tip, pose.Back.Tip) > 100)
                Glint(pose.Back.Tip, Gold * opacity, .46f);
        }

        if (Sewing && frame <= ReleaseFrame && threadedNeedle.IsLoaded)
        {
            Silk(pose.Front.Pivot, pose.Front.Tip, Gold * opacity, 5);
            DawnweaverNeedle.DrawNeedle(threadedNeedle.Value, pose.Front.Tip, pose.Front.Angle, .55f, opacity);
        }
        return false;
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
                Color silk = gold ? new Color(255, 192, 41, 0) : Cyan;
                silk = Color.Lerp(silk, new Color(255, 228, 140, 0), tension * .9f);
                if (snapped && Combo && age <= 2)
                    silk = new Color(255, 250, 232, 0);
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
                        float angle = Stroke(Beat);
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
                Gold * (.58f * flash), 0f, bloom.Size() / 2f,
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
            Meteor(tail, head, (i % 2 == 0 ? Gold : Cyan) * flash, 12 * (1 - progress) + 4);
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

    internal static void Silk(Vector2 a, Vector2 b, Color color, float width)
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
