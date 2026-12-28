using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    // All points are local to the hitbox centre. Never mirror the whole figure
    // to face a new target. The glove on each loop stays the same throughout.
    private static readonly Vector2 Rivet = new(131, 49);
    private static readonly Vector2 Axis = new Vector2(667, 33) - Rivet;
    private static readonly Vector2 BladeScale = new(.37f, .52f);
    private static readonly Vector2 Edge = Axis * BladeScale;
    private static readonly float Tilt = Edge.ToRotation();

    private readonly record struct Blade(Vector2 Pin, float Angle, Vector2 Socket = default, Vector2 Joint = default)
    {
        internal Vector2 Tip => Pin + Angle.ToRotationVector2() * (Edge.Length());
        internal Vector2 Loop(int side) => (new Vector2(-81, side < 0 ? 22 : -22) * BladeScale).RotatedBy(Angle - Tilt);
        internal Vector2 Glove(int side) => Pin + Loop(side);
    }

    private readonly record struct Pull(float Left, float Right, float Cross, float Drag);

    private readonly record struct Pose(Vector2 Chest, float Lean, float Skirt, Leg NearLeg, Leg FarLeg,
        Blade Left, Blade Right, float Join, float Flash, float Steel, float Hips, float ShoulderTurn, float Gaze,
        Pull Pull, float Nod, float Charge, float Strike, float Shot);

    // Draw history is per NPC and contains no textures or encounter state.
    // Discard it on teleport, late join, phase change or a skipped render.
    private sealed class Motion
    {
        internal Pose Now;
        internal readonly Pose[] Past = new Pose[4];
        internal int Count;
        private int tick = int.MinValue;
        private Act phase;
        private float bearing, flight;
        private Vector2 last;
        private int echo;
        private bool locked;
        private ulong lastDraw;

        internal void Sample(CrimsonSeamTailor boss, Vector2 aim, int frame)
        {
            int dt = boss.Tick - tick;
            if (boss.Phase == phase && dt == 0 && echo == boss.EchoTime) return;
            float distanceSq = Vector2.DistanceSquared(last, boss.NPC.Center);
            const int maxGap = 3 * TailorRules.DashSpeed + 1;
            bool reset = boss.Phase != phase || dt is < 1 or > 3 || boss.EchoTime > echo || distanceSq > maxGap * maxGap;
            // A missed render still breaks the trail. Keep only this pass's
            // heading if the gap fits ordinary travel at dash speed.
            bool inPass = frame is >= TailorRules.Lock and < 98 && boss.EchoTime == 0;
            float reach = TailorRules.DashSpeed * dt + 1;
            bool keepHeading = locked && inPass && phase == boss.Phase && dt > 3 &&
                frame - dt >= TailorRules.Lock && distanceSq <= reach * reach;
            bool resetHeading = reset && !keepHeading;
            locked = inPass;
            if (reset)
                Count = 0;
            else
            {
                Count = Math.Min(Count + 1, Past.Length);
                for (int i = Count - 1; i > 0; --i) Past[i] = Past[i - 1];
                Past[0] = Now;
            }
            float target = MathF.Atan2(-aim.X, aim.Y);
            // Carry the locked line through the first few braking frames. The
            // target is almost exactly behind us here, so turning immediately
            // would let a single pixel decide which way the scissors spin.
            float speed = frame switch
            {
                >= TailorRules.Lock and <= TailorRules.Dash => .32f,
                >= 78 and < 98 => .33f * Ramp(frame, 81, 88),
                _ => .205f
            };
            bearing = resetHeading || boss.DashTime > 0 ? target :
                bearing + Math.Clamp(MathHelper.WrapAngle(target - bearing), -speed * dt, speed * dt);
            bearing = MathHelper.WrapAngle(bearing);
            // Choose a turn once at lock. A near-vertical dive must not swap
            // between +pi and -pi when the target crosses behind on braking.
            if (resetHeading || frame <= 50)
                flight = MathF.Atan2(aim.X, -aim.Y);
            // A burst can end an act with the shears still closed. Release
            // from the last visible pose, but never carry the old trail over.
            bool skipStun = phase == Act.Stunned && boss.Phase == phase && tick >= 21 && tick < TailorRules.Reattach
                && boss.Tick >= TailorRules.Reattach;
            bool release = (phase != boss.Phase || skipStun) && tick != int.MinValue
                && Main.GameUpdateCount - lastDraw <= 3 && distanceSq <= 160 * 160;
            Now = Choreograph(boss, frame, bearing, flight, reset && !release ? null : Now, reset ? 1 : dt);
            lastDraw = Main.GameUpdateCount;
            tick = boss.Tick;
            phase = boss.Phase;
            echo = boss.EchoTime;
            last = boss.NPC.Center;
        }
    }

    private static readonly ConditionalWeakTable<CrimsonSeamTailor, Motion> Poses = new();

    private static float Hold(float t, int start, int peak, int through, int end) =>
        Ramp(t, start, peak) - Ramp(t, through, end);

    // Advance along the remaining arc, not the arc between two moving poses.
    // Once a sweep has started, the *unused* end of it can cross ±π freely.
    private static float Sweep(float current, float goal, float before, float after)
    {
        float share = after >= 1 ? 1 : (after - before) / (1 - before);
        return current + MathHelper.WrapAngle(goal - current) * share;
    }

    private static Pose Choreograph(CrimsonSeamTailor boss, int frame, float bearing, float flight, Pose? previous, int dt)
    {
        int tick = boss.Tick;
        TailorPattern pattern = boss.Pattern;
        bool battle = boss.HasAim;
        int time = battle ? pattern.Beat : -1;
        int volley = battle ? pattern.VolleyFrame : -1;
        bool cross = boss.Phase == Act.Cross;
        bool cage = boss.Phase == Act.Cage;
        float hanging = boss.Phase == Act.Hunt ? 1 - Ramp(tick, -88, -48) : 0;
        float salute = boss.Phase == Act.Hunt ? Hold(tick, -69, -42, -34, -3) : 0;
        // Lift first from the right shoulder, then cast the star across the
        // body. The first entrance carries straight through frame zero.
        float turnOver = cross ? Hold(tick, -TailorRules.Turn, -25, -17, 4) : 0;
        float wrench = cross ? Hold(tick, -26, -17, -8, 9) : 0;
        float strain = cross ? Hold(tick, -21, -17, -8, -2) : 0;
        float castStar = cross ? Hold(tick < 0 ? tick : time, pattern.Cycle == 0 ? -7 : 0, 7, 12, 33) : 0;
        bool shatter = boss.Phase == Act.Shatter;
        bool stunned = boss.Phase == Act.Stunned;
        int beat = tick + (stunned ? boss.StitchEnd : shatter || boss.Phase == Act.Sever ? TailorRules.Weave : 0);
        bool stitching = boss.Phase is Act.Stitch or Act.Stunned or Act.Sever;
        // Stop the attempted cut where the player interrupted it. The first
        // upward glance still resolves even if the knot breaks immediately.
        int attempt = stitching && boss.Open ? Math.Max(boss.BrokenAt, Math.Min(beat, 12)) : beat;
        float breath = MathF.Sin(beat * .054f);
        float sway = MathF.Sin(beat * .043f - 1.2f);
        float wind = Math.Clamp(boss.NPC.velocity.X / 22, -1f, 1f);
        float direction = -MathF.Sin(bearing);
        float hitch = Hold(frame, 8, 19, 28, 43);
        float lift = Hold(frame, 14, 28, 30, 43);
        float coil = Hold(frame, 29, 48, 54, TailorRules.Dash);
        float lunge = Hold(frame, 54, 61, 74, 86);
        float stretch = Hold(frame, 60, 69, 70, 81);
        float stop = Hold(frame, 75, 80, 84, 96);
        float swing = Hold(frame, 80, 88, 89, 97) - .42f * Hold(frame, 89, 98, 99, 108);
        float cloth = Hold(frame, 58, 68, 77, 91);
        float dive = Hold(frame, 50, 64, 74, 89);
        if (boss.EchoTime > 0 || (frame is >= 60 and < 78 && boss.DashTime == 0))
            lunge = stretch = stop = swing = cloth = dive = 0;
        float counter = battle && boss.EchoTime > 0 ? Hold(25 - boss.EchoTime, 0, 6, 8, 16) : 0;
        float riposte = Hold(25 - boss.EchoTime, 8, 16, 16, 25);
        float weave = 0, finish = 0;
        bool finale = boss.Phase is Act.Curtain or Act.Shatter;
        // Carry the release across the phase boundary even for a last-tick
        // knot break. The wrists go first, leaving the left shoulder loaded.
        int release = ReleaseAge(boss);
        float released = Ramp(release, shatter ? 11 : 8, shatter ? 19 : 21);
        float broken = stunned ? released * (1 - Reattach(tick, 2)) : released;
        float kneel = stitching ? released * (stunned ? 1 - Ramp(tick, TailorRules.Reattach + 4, 147) : 1) : 0;
        // Two complete breaths between 22 and 126. A fast kill can skip
        // this interval entirely without jumping to the opposite exhale.
        float pant = stunned ? MathF.Sin((tick - 22) * MathHelper.TwoPi / 52) * Hold(tick, 0, 16, 117, 126) : 0;
        float resist = stitching ? Hold(attempt, 0, 10, 68, 98) * (1 - Ramp(release, 0, 12)) : 0;
        float snip = stitching ? Hold(attempt, 14, 35, 64, 86) * (1 - Ramp(release, 0, 18)) : 0;
        float clamp = stitching ? ClampThread(attempt) * (1 - Ramp(release, 0, 11)) : 0;
        float hang = finale ? Ramp(beat, TailorRules.Weave - 60, TailorRules.Arrival) : 0;
        Suspension suspended = hang > 0 ? Suspend(beat - TailorRules.Weave) : default;
        float steel = boss.Fighting ? (boss.Phase == Act.Hunt ? Ramp(tick, -62, -28) : 1) : 0;
        if (boss.Phase is Act.Stitch or Act.Curtain || stunned)
        {
            weave = Ramp(beat, 0, 26) * (stunned ? 1 - Reattach(tick, 2) : 1);
            finish = Ramp(beat, TailorRules.Weave - 40, TailorRules.Weave);
            steel = finale ? 1 - Hold(beat, 0, 21, TailorRules.Weave - 60, TailorRules.Arrival)
                : (1 - Ramp(attempt, 85, 108)) * (1 - Ramp(release, 0, 18));
        }
        if (boss.Phase == Act.Sever)
        {
            finish = 1 - Ramp(tick, 0, 9);
            weave = 1 - Ramp(tick, 3, 14);
        }
        if (cage) steel = Ramp(tick, 0, 16);
        if (shatter) steel = weave = finish = 1;
        finish *= 1 - released;

        // The first projectile update is on the firing tick.
        int first = pattern.FirstCut + TailorRules.Warning - 1;
        int last = first + (pattern.Count - 1) * pattern.Step;
        float cutting = Hold(time, first - 31, first - 12, last + 5, last + 15);
        float join = Math.Max(snip, Math.Max(Hold(frame, 29, 44, 99, 108), cutting));
        join *= Math.Max(0, 1 - counter - riposte);
        float close = lunge > 0 ? Hold(frame, 55, 60, 79, 87) : 0;
        float slash = 0, gather = 0, thrust = 0;
        float flash = Math.Max(Hold(frame, 41, 44, 45, 50), Hold(time, first - 15, first - 12, first - 11, first - 6));
        float strike = boss.DashTime > 0 ? 1 - Ramp(frame, TailorRules.Dash, TailorRules.Dash + 7) : 0;
        void Snip(int age, float weight, bool final = false)
        {
            float squeeze = Hold(age, -5, 0, final ? 5 : 2, final ? 12 : 8);
            float pull = Hold(age, -11, -7, -6, 0);
            float push = Hold(age, -6, 0, final ? 4 : 1, final ? 13 : 8);
            close = Math.Max(close, squeeze);
            gather += pull * weight;
            slash += (pull - push * .52f) * weight;
            thrust += (push - pull * .7f) * MathF.Abs(weight);
            strike = Math.Max(strike, Hold(age, -1, 0, 1, TailorRules.CutDuration));
        }
        Snip(frame - (TailorRules.Dash + TailorRules.Warning - 1), .72f);
        if (cross) Snip(time - TailorRules.SpinWarning, -.64f);
        for (int i = 0; i < pattern.Count; ++i)
            Snip(time - first - i * pattern.Step, (i % 2 == 0 ? 1 : -1) * (i == pattern.Count - 1 ? 1.24f : .9f),
                i == pattern.Count - 1);

        // Each firing tick lands between a shoulder wind-up and a wrist follow-through.
        static float Fan(int f) => Hold(f, 104, 112, 113, 125);
        static float PointThrust(int f) => Hold(f, 128, 137, 138, 147);
        static float Throw(int f) => Hold(f, 142, 150, 153, 169);
        float fan = Fan(volley), point = PointThrust(volley), cast = Throw(volley);
        float draw = Hold(volley, 99, 105, 106, 112) + Hold(volley, 117, 128, 129, 137) + Hold(volley, 139, 144, 145, 150);
        float drive = fan + point + cast - .67f * draw;
        float pivot = direction * (fan - point + cast);
        // One shoulder is caught first. On braking the line arrests the
        // collar while the suspended waist swings past and back underneath.
        int lead = pattern.Cycle % 2 == 0 ? -1 : 1;
        if (cage && time < TailorPattern.Return) lead = -lead;
        float shot = lead * (Hold(volley, 111, 112, 113, 118) - Hold(volley, 136, 137, 138, 143)
            + Hold(volley, 149, 150, 151, 156));
        float tug = -lead * hitch;
        float travel = MathF.Sin(flight);
        float pendulum = travel * swing;
        float tension = Math.Clamp(.58f + .12f * breath + .18f * lift + .3f * coil + .4f * dive
            + .52f * stop + .3f * Math.Abs(slash) + .22f * finish + .4f * snip, 0, 1);
        // As the cuffs come loose the shoulders take the load, alternating
        // each snip. Let the pelvis and hem arrive after the leading shoulder.
        float whip = cage ? lead * (Hold(frame, 29, 46, 54, 62) - Hold(frame, 74, 86, 91, 108)) : 0;
        float reel = cage ? cutting * MathF.Sin((time - first) * MathHelper.Pi / pattern.Step) : 0;
        float torque = .85f * turnOver - castStar - .76f * hanging + .57f * salute + whip + reel;
        float bias = .28f * tug - .16f * direction * coil + .19f * pivot - .24f * slash + .055f * sway - .35f * torque;
        Pull pull = new(MathHelper.Lerp(Math.Clamp(tension + bias, 0, 1), 1, broken),
            Math.Clamp(tension - bias + .3f * wrench + .24f * resist, 0, 1) * (1 - broken),
            stitching ? 0 : join * (.6f + .4f * close),
            -100 * travel * cloth - 18 * wind + 26 * pendulum);
        float lean = .05f * sway + .12f * wind + .13f * tug + .27f * torque + direction * (-.32f * coil
            + .29f * thrust + .39f * drive) + .2f * slash + .29f * counter - .49f * pendulum;
        lean = MathHelper.Lerp(lean, flight * .77f + direction * .1f * stretch, dive);
        lean -= .49f * turnOver + .24f * resist - .23f * clamp;
        lean = MathHelper.Lerp(lean, .46f + .055f * pant, broken);
        float hips = MathHelper.Lerp(-.14f * torque - .09f * tug - .17f * pivot + .11f * slash + .18f * pendulum
            + .08f * direction * coil - .48f * kneel - .21f * broken, .10f * flight, dive);
        float turn = Math.Clamp(.32f * (pull.Left - pull.Right) + .19f * pivot - .15f * direction * draw
            - .18f * slash - .09f * direction * coil + .17f * pendulum - .14f * turnOver, -.4f, .4f);
        float nod = Math.Clamp(.78f + .17f * breath - .42f * lift - .75f * coil - dive
            - .68f * join - .7f * Math.Abs(drive) - finish + broken + hanging - salute - turnOver - castStar - resist, 0, 1);
        float gaze = -.19f * nod + direction * (.22f * draw + .19f * coil - .14f * stretch)
            - .18f * pivot - .23f * slash + .21f * pendulum + .45f * broken + .12f * pant + .38f * resist;
        float skirt = -.26f * wind - .31f * travel * cloth + .4f * pendulum + .1f * sway - .2f * slash - .24f * pivot - .28f * torque;
        Vector2 chest = new(direction * (-7 * coil + 7 * lunge + 8 * stretch + 14 * drive + 12 * thrust)
                + 5 * slash - 4 * tug + 18 * pendulum - 7 * broken - 9 * torque,
            -3 * breath * (1 - broken) - 5 * hitch - 6 * coil - 5 * lift - 7 * stretch - 10 * stop + 18 * broken - 14 * finish
            + 14 * hanging - 10 * salute - 21 * turnOver + 8 * castStar + 7 * reel * reel
            + 4 * pant - 9 * snip - 6 * clamp
            + 9 * draw + 6 * MathF.Abs(gather) - 6 * thrust + 4 * fan - 9 * point + 9 * cast + 5 * slash);
        if (hang > 0)
        {
            chest = Vector2.Lerp(chest, suspended.Waist, hang);
            lean = MathHelper.Lerp(lean, suspended.Lean, hang);
            turn = MathHelper.Lerp(turn, suspended.Turn, hang);
        }
        int entry = cross ? tick + TailorRules.Turn : cage || boss.Phase is Act.Stitch or Act.Curtain ? tick : 12;
        float settle = 1;
        if (entry < 12 && previous is Pose old)
        {
            if (entry == 0) return old with { Flash = 0, Strike = 0, Shot = 0, Charge = 0 };
            float before = Ramp(entry - dt, 0, 12);
            settle = (Ramp(entry, 0, 12) - before) / (1 - before);
            chest = Vector2.Lerp(old.Chest, chest, settle);
            lean = MathHelper.Lerp(old.Lean, lean, settle);
            hips = MathHelper.Lerp(old.Hips, hips, settle);
            turn = MathHelper.Lerp(old.ShoulderTurn, turn, settle);
            gaze = MathHelper.Lerp(old.Gaze, gaze, settle);
            steel = MathHelper.Lerp(old.Steel, steel, settle);
            skirt = MathHelper.Lerp(old.Skirt, skirt, settle);
            nod = MathHelper.Lerp(old.Nod, nod, settle);
            pull = new(MathHelper.Lerp(old.Pull.Left, pull.Left, settle), MathHelper.Lerp(old.Pull.Right, pull.Right, settle),
                MathHelper.Lerp(old.Pull.Cross, pull.Cross, settle), MathHelper.Lerp(old.Pull.Drag, pull.Drag, settle));
        }
        Vector2 collar = chest + new Vector2(0, -42).RotatedBy(lean);
        Vector2 ShoulderPoint(int side) => collar + new Vector2(side * 25, 0).RotatedBy(lean + turn);

        // Both arm segments are in blade space. Swing the whole chain about
        // the shoulder, keeping the glove on its handle throughout the catch.
        static Blade Swing(int side, float angle, Vector2 socket, Vector2 upper, Vector2 fore)
        {
            Vector2 joint = socket + upper.RotatedBy(angle);
            Vector2 hand = joint + fore.RotatedBy(angle);
            Blade blade = new(Vector2.Zero, angle, socket, joint);
            return blade with { Pin = hand - blade.Loop(side) };
        }

        // The near hand cuts down, the other sweeps back up, then the first
        // pitches the shuttle. Keep that assignment through target crossovers.
        Blade Side(int side, float? prior)
        {
            Blade lastGrip = side < 0 ? suspended.Left : suspended.Right;
            if (hang >= 1) return lastGrip;
            bool front = side == lead;
            // The reversed pass already has the leading glove on the far
            // side. A full wind-up here would send it around the mask twice.
            float load = front ? (cross ? .28f : 1) * Hold(volley, 99, 105, 106, 112) + Hold(volley, 137, 144, 145, 150)
                : Hold(volley, 115, 126, 129, 137);
            float guard = (front ? point : fan + cast) * (1 - load);
            float reach = front ? fan + cast : point;
            float raise = front ? lift : Hold(frame, 18, 32, 33, 44);
            raise += (side > 0 ? 1.48f : .24f) * wrench + (side < 0 ? 1.4f : .32f) * castStar
                + (side > 0 ? .83f : .42f) * salute;
            float spread = .95f + side * .21f + .08f * sway + (1.17f - side * .23f) * raise + (front ? 1.68f : .72f) * load
                + .94f * guard + 1.08f * counter - 2.1f * riposte;
            float arm = .61f + side * .08f + .09f * breath + 1.08f * raise + (front ? 1.55f : .54f) * load
                + 1.16f * guard + .92f * counter - 1.32f * riposte;
            float loom = finale ? 2.24f + .47f * finish
                : 1.16f + .46f * side * sway + 1.05f * finish;
            arm = MathHelper.Lerp(arm, loom, weave);
            int cutAt = side > 0 ? 0 : 4;
            float loose = boss.Phase == Act.Hunt ? 1 - Ramp(tick, side > 0 ? -84 : -71, side > 0 ? -55 : -42)
                : Ramp(release, cutAt, cutAt + 16);
            if (stunned) loose *= 1 - Reattach(tick, side > 0 ? 0 : 1);
            Vector2 shoulder = ShoulderPoint(side);
            Blade flat = new(Vector2.Zero, 0);
            Vector2 handleToTip = flat.Tip - flat.Glove(side);
            Vector2 along = handleToTip.SafeNormalize(Vector2.UnitX);
            Vector2 fore = along * 35;
            float angle = MathHelper.PiOver2 - side * spread + lean * .32f;
            float rest = MathHelper.PiOver2 - side * arm + lean;
            angle = MathHelper.Lerp(angle, rest, weave);
            // The puppeteer snatches one wrist. Both hands resist, just
            // out of phase. The grip, blade and sleeve tremble together.
            angle += strain * .058f * MathF.Sin(tick * 1.71f + side);
            rest += strain * .044f * MathF.Sin(tick * 1.71f + side - .6f);
            float brace = MathHelper.PiOver2 - side * (side > 0 ? 2.15f : 2.39f);
            angle = MathHelper.Lerp(angle, brace, resist);
            rest = MathHelper.Lerp(rest, brace + side * .47f, resist);
            // A released sleeve hangs in world space even while the body rolls.
            float down = MathHelper.PiOver2 + .05f * sway - .08f * side;
            angle = MathHelper.Lerp(angle, down + .1f * side, loose);
            rest = MathHelper.Lerp(rest, down - .12f * side, loose);
            Vector2 upper = (rest - angle).ToRotationVector2() * 27;
            if (hang > 0)
            {
                Vector2 target = (lastGrip.Joint - lastGrip.Socket).RotatedBy(-lastGrip.Angle);
                upper = Vector2.Lerp(upper, target, hang);
                fore = Vector2.Lerp(fore, (lastGrip.Glove(side) - lastGrip.Joint).RotatedBy(-lastGrip.Angle), hang);
                shoulder = Vector2.Lerp(shoulder, lastGrip.Socket, hang);
                angle = Sweep(angle, lastGrip.Angle, 0, hang);
            }
            if (settle < 1 && previous is Pose start)
            {
                Blade from = side < 0 ? start.Left : start.Right;
                Vector2 oldUpper = from.Joint - from.Socket;
                float elbow = Sweep(oldUpper.ToRotation() - from.Angle, rest - angle, 0, settle);
                upper = elbow.ToRotationVector2() * MathHelper.Lerp(oldUpper.Length(), 27, settle);
                shoulder = Vector2.Lerp(from.Socket, shoulder, settle);
                fore = Vector2.Lerp((from.Glove(side) - from.Joint).RotatedBy(-from.Angle), fore, settle);
                angle = Sweep(from.Angle, angle, 0, settle);
            }
            if (reach > 0)
            {
                float Follow(int t) => side * .94f * (front ?
                    Ramp(t, 112, 117) - Ramp(t, 125, 133) + Ramp(t, 150, 157) : Ramp(t, 137, 142));
                float cut = MathHelper.PiOver2 + bearing + Follow(volley);
                Vector2 ray = cut.ToRotationVector2();
                // The extended arm and tip lie on the same ray from the
                // shoulder. Correct for the shoulder's offset from the shot.
                upper = Vector2.Lerp(upper, along * 27, reach);
                Vector2 stroke = upper + fore + handleToTip;
                float offset = ray.X * shoulder.Y - ray.Y * shoulder.X;
                cut -= stroke.ToRotation() + MathF.Asin(Math.Clamp(offset / stroke.Length(), -1, 1));
                int f = volley - dt;
                float before = front ? Fan(f) + Throw(f) : PointThrust(f);
                if (prior is not float lastAngle || before == 0)
                    angle = Sweep(angle, cut, 0, reach);
                else if (reach >= before)
                    angle = Sweep(lastAngle, cut, before, reach);
                else
                    angle = Sweep(lastAngle + Follow(volley) - Follow(f), angle, 1 - before, 1 - reach);
            }
            return Swing(side, angle, shoulder, upper, fore);
        }

        // Gather over the right shoulder so the raised cuff clears the mask.
        // Lift the jaws into the thread as the handles close.
        Vector2 origin = stitching ? collar + new Vector2(19, 0) : collar;
        float heading = stitching ? -.54f - .07f * clamp : MathHelper.PiOver2 + bearing + .58f * slash + .25f * direction * coil;
        Vector2 axis = heading.ToRotationVector2();
        Vector2 across = new(axis.Y, -axis.X);
        // As the shoulders turn edge-on, the sleeves emerge closer to the
        // collar. A high, crossing cut has less room to spread than a low cut.
        Vector2 shoulderAxis = (lean + turn).ToRotationVector2();
        float facing = Vector2.Dot(shoulderAxis, across);
        float turnIn = 1 - Math.Max(0, facing);
        float width = 23 - 18 * turnIn * turnIn;
        float span = width * facing;
        float depth = Math.Clamp(width * Vector2.Dot(shoulderAxis, axis), -4, 4);
        Vector2 socketOffset = across * span + axis * depth;
        // The wider the projected shoulder span, the farther the handles can
        // part. Allow up to .185 radians of give at either wrist.
        float reachLimit = .40f + .016f * span;
        float opening = stitching ? .22f : Math.Min(.36f + .23f * coil + .34f * MathF.Abs(gather), reachLimit);
        float gap = MathHelper.Lerp(opening, .019f, stitching ? clamp : close);

        // Work backwards from the shared rivet through the two handle eyes.
        // Let the wrists yield slightly at full spread, then spend the rest
        // of each upper arm's length reaching forward as the blades close.
        float foreAngle = Math.Min(gap, reachLimit - .185f);
        float foreLength = 32 - 3 * coil + 3 * stretch;
        Vector2 loop = new Blade(Vector2.Zero, gap).Loop(1);
        float elbowSpan = -loop.Y + foreLength * MathF.Sin(foreAngle);
        float lateral = elbowSpan - span;
        float advance = MathF.Sqrt(Math.Max(64, 27 * 27 - .70f * lateral * lateral));
        Vector2 pin = origin + axis * (advance - loop.X + foreLength * MathF.Cos(foreAngle));

        Blade Catch(int side)
        {
            float? prior = side < 0 ? previous?.Left.Angle : previous?.Right.Angle;
            if (join == 0) return Side(side, prior);
            Vector2 socket = origin + socketOffset * side;
            Blade locked = new(pin, heading + side * gap, socket);
            Vector2 fore = (heading + side * foreAngle).ToRotationVector2() * (foreLength - side * depth * .55f);
            locked = locked with { Joint = locked.Glove(side) - fore };
            if (join == 1) return locked;
            Blade free = Side(side, prior);
            float before = previous?.Join ?? 0;
            float angle = stitching ? MathHelper.Lerp(free.Angle, locked.Angle + (side < 0 ? MathHelper.TwoPi : 0), join)
                : join >= before
                ? Sweep(prior ?? free.Angle, locked.Angle, before, join)
                : Sweep(prior.Value, free.Angle, 1 - before, 1 - join);
            // Blend elbow angles in blade space. Interpolating the positions
            // directly could shorten the sleeve to zero on a reversal.
            Vector2 a = free.Joint - free.Socket, b = locked.Joint - socket;
            float from = MathHelper.WrapAngle(a.ToRotation() - free.Angle);
            float to = MathHelper.WrapAngle(b.ToRotation() - locked.Angle);
            Vector2 upper = MathHelper.Lerp(from, to, join).ToRotationVector2()
                * MathHelper.Lerp(a.Length(), b.Length(), join);
            Vector2 lower = Vector2.Lerp((free.Glove(side) - free.Joint).RotatedBy(-free.Angle),
                fore.RotatedBy(-locked.Angle), join);
            return Swing(side, angle, Vector2.Lerp(free.Socket, socket, join), upper, lower);
        }
        float trail = (.23f * lean + .17f * wind - .42f * pendulum + .05f * sway - .12f * tug
            - .11f * slash - .1f * pivot - .26f * torque) * (1 - broken);
        trail = MathHelper.Lerp(trail, flight - .07f * travel, dive);
        // A diving knee may still be above the hip when the attack ends.
        // Unwind the old arc over the same release as the spine and wrists.
        if (settle < 1 && previous is Pose priorPose)
        {
            Leg oldLeg = priorPose.NearLeg;
            trail = MathHelper.Lerp(.5f * (oldLeg.Thigh + oldLeg.Shin) - .075f, trail, Math.Min(1, 2 * settle));
        }
        Leg Foot(int side, Leg? prior) => Step(side, chest, lean + hips, trail,
            MathF.Sin(.056f * beat - 1.4f + .65f * side) * (1 - .76f * broken), broken, dive, prior, dt, kneel);
        float charge = Math.Clamp(coil + Math.Abs(gather) + draw + salute + turnOver + castStar, 0, 1);
        return new Pose(chest, lean, skirt, Foot(1, previous?.NearLeg), Foot(-1, previous?.FarLeg),
            Catch(-1), Catch(1), join, flash, steel, hips, turn, gaze, pull, nod, charge, strike, shot);
    }
}
