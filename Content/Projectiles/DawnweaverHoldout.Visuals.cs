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
    private int ImpactFrame => Combo ? ComboFinalFrame : CutFrame;
    // Composite arms take a player-relative angle. The attack, threads and sprite
    // use world space, so convert back after locating the hand under reversed gravity.
    private Vector2 BladeDirection
    {
        get
        {
            Vector2 direction = Cutting ? Aim.RotatedBy(Facing * Swing(ActionFrame)) : Aim;
            return new Vector2(direction.X, direction.Y * Owner.gravDir);
        }
    }

    private static float Ease(float t, float from, float to) => MathHelper.SmoothStep(0, 1, (t - from) / (to - from));

    private static float Reopen(float frame)
    {
        float phase = (frame - CutFrame) % ComboInterval / ComboInterval;
        return 1 - Math.Abs(2 * phase - 1);
    }

    private static float BackSwing(int beat) => (beat % 2 == 0 ? 1f : -1f) * (.18f + .046f * beat);

    private float Swing(float frame)
    {
        if (frame < CutFrame)
            return -.45f * Ease(frame, 0, 8) * (1 - Ease(frame, 8, CutFrame));
        if (Combo && frame < ComboFinalFrame)
            return BackSwing((int)(frame - CutFrame) / ComboInterval) * Reopen(frame);
        float age = frame - ImpactFrame;
        float follow = Combo ? 3 : 6;
        return .47f * Ease(age, 1, follow) * (1 - Ease(age, follow, CutDuration - 1 - ImpactFrame));
    }

    private float Opening(float frame)
    {
        // One closed tick per contact. The wrist alternates on each rebound while the
        // blades open progressively wider, leaving the largest rebound for the last cut.
        if (frame < CutFrame)
            return .84f * Ease(frame, 1, CutFrame - 3) * (1 - Ease(frame, CutFrame - 2, CutFrame));
        if (Combo && frame < ComboFinalFrame)
            return (.29f + .17f * ((int)(frame - CutFrame) / ComboInterval)) * Reopen(frame);
        return 0;
    }

    private float CutReach(float frame)
    {
        if (frame < CutFrame)
            return MathHelper.Lerp(IdleReach, Reach, .83f * Ease(frame, 0, 12) + .17f * Ease(frame, 14, CutFrame));
        if (Combo && frame < ComboFinalFrame)
            return Reach * (1 - .08f * Reopen(frame));
        return MathHelper.Lerp(Reach, IdleReach, Ease(frame, ImpactFrame + 1, CutDuration - 1));
    }

    // Both blades curve in the same direction. Flip the pair together when facing
    // left or inverted. Each rotates about the rivet with its opposite finger loop.
    private static readonly Vector2 Rivet = new(131, 49);
    private static readonly Vector2 UpperGrip = new Vector2(50, 72) - Rivet;
    private static readonly Vector2 LowerGrip = new Vector2(50, 28) - Rivet;
    private static readonly Vector2 BladeAxis = new Vector2(667, 33) - Rivet;
    private static readonly float AxisTilt = BladeAxis.ToRotation();
    private static readonly float BladeLength = BladeAxis.Length();

    private readonly record struct ShearPose(Vector2 Hinge, float Rotation, float Spread, float Scale)
    {
        public Vector2 Tip(float side) => Hinge + (Rotation + side * Spread).ToRotationVector2() * (BladeLength * Scale);
    }

    private ShearPose Pose(Vector2 hand, Vector2 closedTip, float spread)
    {
        // Locate the moving midpoint of the grips in the blade's local frame. Always
        // keep that point on the hand and both tips exactly at closedTip on contact.
        Vector2 grip = (UpperGrip.RotatedBy(-spread - AxisTilt) + LowerGrip.RotatedBy(spread - AxisTilt)) * .5f;
        grip.Y *= Facing;
        Vector2 span = closedTip - hand;
        float rotation = span.ToRotation() - (new Vector2(BladeLength, 0) - grip).ToRotation();
        float radius = MathF.Sqrt(BladeLength * BladeLength + grip.LengthSquared() -
            2 * BladeLength * grip.X * MathF.Cos(spread));
        float scale = span.Length() / radius;
        return new ShearPose(hand - grip.RotatedBy(rotation) * scale, rotation, spread, scale);
    }

    private void DrawBlades(ShearPose pose, Color upper, Color lower)
    {
        if (!ModVfxAssets.TryGet(lowerBlade, out Texture2D bottom))
            return;
        for (int i = 1; i >= -1; i -= 2)
        {
            Texture2D blade = i < 0 ? TextureAssets.Projectile[Type].Value : bottom;
            Vector2 origin = Facing < 0 ? new Vector2(Rivet.X, blade.Height - Rivet.Y) : Rivet;
            Main.EntitySpriteDraw(blade, pose.Hinge - Main.screenPosition, null, i < 0 ? upper : lower,
                pose.Rotation + Facing * (i * pose.Spread - AxisTilt), origin, pose.Scale,
                Facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        float opacity = Projectile.owner == Main.myPlayer ? 1f : .32f;
        int frame = ActionFrame;
        Vector2 direction = BladeDirection;
        Vector2 hand = Owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full,
            direction.ToRotation() - MathHelper.PiOver2);
        if (Owner.gravDir < 0)
        {
            direction.Y = -direction.Y;
            hand.Y = Owner.Bottom.Y + Owner.position.Y - hand.Y;
        }
        hand.Y += Owner.gfxOffY;
        float reach = Cutting ? CutReach(frame) : IdleReach;
        float spread = Cutting ? Opening(frame) : Sewing ? .14f * (1 - Ease(frame, 0, 7)) : 0;
        ShearPose pose = Pose(hand, Owner.MountedCenter + direction * reach, spread);

        if (Cutting)
            DrawSlash(hand, pose, opacity);
        if (ReturnAge >= 0 && returnCount > 1)
        {
            DrawThreads(returnPath[0], opacity, ReturnAge);
            if (Combo)
                DrawReturn(opacity);
        }
        else if (stitchCount > 0)
            DrawThreads(hand, opacity);

        // Keep the sprite's metal values intact. The two colored wakes sit behind it.
        DrawBlades(pose, Color.White * opacity, Color.White * opacity);
        if (Cutting)
            Glint(pose.Hinge, (Combo ? Gold : Cyan) * (.68f * opacity), .14f + .22f * pose.Scale);
        if (Precision || Flurry && BeatAge == 0)
        {
            Glint(pose.Tip(-Facing), Gold * opacity, .52f);
            if (spread > .01f)
                Glint(pose.Tip(Facing), Gold * opacity, .52f);
        }
        if (Cutting && frame >= ImpactFrame)
        {
            float flash = 1 - Ease(frame - ImpactFrame, 0, Combo ? ReturnFrames - 1 : 6);
            Glint(pose.Tip(1), new Color(255, 233, 158, 0) * (flash * opacity), Combo ? 1.08f : .64f);
        }

        if (!Cutting && !Sewing && threadedNeedle.IsLoaded)
        {
            Vector2 side = new Vector2(-Aim.Y, Aim.X) * Facing;
            Vector2 needleTip = hand + (Aim * .6f + side * .21f) * IdleReach;
            DawnweaverNeedle.DrawNeedle(threadedNeedle.Value, needleTip, Aim.ToRotation(), 1.08f, opacity);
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
                        float angle = BackSwing(Beat);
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
