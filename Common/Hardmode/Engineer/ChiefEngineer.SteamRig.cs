using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public sealed partial class ChiefEngineer
{
    // The hull is removed on the killing hit. Let the last steam and slag
    // coast on their own. Cleanup/despawn never runs the strike hook.
    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server || NPC.life > 0 || Encounter <= 0) return;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 valve = NPC.Center + new Vector2(side * 128, -100);
            for (int i = 0; i < 9; i++)
            {
                Vector2 jet = new(side * (2 + .84f * i), -2 - (i % 3));
                Dust.NewDustPerfect(valve, DustID.Smoke, jet, 125, Color.LightSteelBlue, 1.55f).noGravity = true;
                Dust.NewDustPerfect(NPC.Center, DustID.Torch, new Vector2(jet.X, -i * .95f), 0, default, 1.6f);
                Dust.NewDustPerfect(NPC.Center + new Vector2(side * 156, 68), DustID.Iron,
                    new Vector2(side * (i % 4 + 1), -i * .72f), 0, default, 1.25f);
            }
        }
    }

    // All points are in one frame of the sheet. The brass hub sits 14 px
    // below the canvas midpoint and tracks NPC.Center in both poses.
    private readonly struct SteamRig
    {
        internal static readonly Vector2 FrameSize = new(480, 336);
        internal static readonly Vector2 Hub = new(240, 182);
        private static readonly Vector2 Crown = new(240, 2);
        private static readonly Vector2 Eye = new(226, 70);
        private static readonly Vector2 TallStack = new(186, 20);
        private static readonly Vector2 ShortStack = new(146, 50);
        private static readonly Vector2 Grille = new(114, 126);
        private static readonly Vector2 Pin = new(74, 194);
        private static readonly Vector2 Cuff = new(70, 208);
        private static readonly Vector2 Ember = new(200, 214);
        private static readonly Rectangle Cap = new(98, 74, 28, 12);
        private static readonly Rectangle Stem = new(102, 86, 20, 6);
        private static readonly Rectangle Rod = new(46, 184, 44, 8);
        private static readonly Rectangle Wrist = new(0, 192, 110, 38);
        private static readonly Rectangle Fist = new(0, 230, 132, 106);

        private readonly SpriteBatch batch;
        private readonly Texture2D metal, bloom, streak, flare;
        private readonly Vector2 origin, wake, feedback;
        private readonly int row, clock, phase, flash;
        private readonly float open;

        internal SteamRig(SpriteBatch batch, Texture2D sheet, int row, Vector2 center, ChiefEngineer boss)
        {
            this.batch = batch;
            metal = sheet;
            this.row = row;
            origin = center - Hub;
            clock = boss.Clock;
            phase = boss.Phase;
            flash = boss.flash;
            feedback = Hub + (boss.feedback - boss.NPC.Center);
            wake = -boss.NPC.velocity * 5f;
            open = Ease((EngineerCycle.Expose - boss.exposed) / 9f) * Ease(boss.exposed / 16f);
            ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out bloom);
            ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out streak);
            ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out flare);
        }

        private static float Ease(float t) => MathHelper.SmoothStep(0, 1, t);

        private static Vector2 Mirror(Vector2 point, int side) =>
            side < 0 ? point : new Vector2(FrameSize.X - point.X, point.Y);

        private static Rectangle Mirror(Rectangle rect, int side) =>
            side < 0 ? rect : new Rectangle((int)FrameSize.X - rect.Right, rect.Y, rect.Width, rect.Height);

        // One joint maps coordinates on the original sheet into a parent's
        // pose. All hardware and emission points use the same joint chain.
        private readonly record struct Joint(Vector2 Pivot, Vector2 Position, float Angle)
        {
            internal Vector2 At(Vector2 point) => Position + (point - Pivot).RotatedBy(Angle);
            internal Joint Bend(Vector2 pivot, float turn) => new(pivot, At(pivot), Angle + turn);
        }

        private readonly record struct Stroke(int Beat, int Age)
        {
            internal int Lead => Beat switch { 1 => -1, 2 => 1, _ => 0 };
            internal float Power(int side) => Lead == 0 || Lead == side ? 1 : .28f;
        }

        internal void Draw()
        {
            // Wind-up and recoil overlap on the last phase's 24-tick beat.
            // Reconstruct both from the encounter clock even on late join.
            Stroke winding = default, fired = new(0, 24);
            for (int i = 0; i < FoundrySalvo.Warning + 24 && i <= clock; i++)
            {
                int salvo = FoundrySalvo.Beat(phase, clock - i);
                if (salvo == 0) continue;
                int age = i - FoundrySalvo.Warning;
                if (age >= 0)
                {
                    fired = new(salvo, age);
                    break;
                }
                winding = new(salvo, age);
            }
            float load = winding.Beat == 0 ? 0 : Ease(1 + winding.Age / (float)FoundrySalvo.Warning);
            float heat = Math.Max(load, 1 - Ease(fired.Age / 10f));
            float pressure = .50f + .24f * heat + .16f * open;

            // Roll away from the lead fist. Counter-steer with the thrusters
            // without ever sliding the brass target off the actual hitbox.
            float t = fired.Age;
            float lean = -winding.Lead * load + fired.Lead * (-1 + 1.8f * Ease(t / 5)
                - 1.04f * Ease((t - 5) / 9) + .24f * Ease((t - 14) / 9));
            float roll = .027f * MathF.Sin(clock * .058f) - wake.X * .0018f
                + .126f * lean * (1 - .76f * open);
            Joint torso = new(Hub, Hub, roll);
            Steam(torso.At(Crown), 0, clock, 1, pressure);
            for (int side = -1; side <= 1; side += 2)
            {
                int offset = side < 0 ? 0 : 17;
                Steam(torso.At(Mirror(TallStack, side)), side, clock + offset, .83f, pressure * .9f);
                if (phase >= 2)
                    Steam(torso.At(Mirror(ShortStack, side)), side, clock + offset + 9, .65f, pressure * .75f);
                if (clock <= 32)
                {
                    Vent(torso, side, 0);
                    if (phase >= 2) Vent(torso, side, 1);
                }
                Arm(torso, side, winding.Power(side) * load, fired);
            }
            for (int side = -1; side <= 1; side++)
                Exhaust(torso, side, heat);

            // Cover the inboard shoulder bearings, then follow the gaps
            // between the dark return pipes and gauntlets down the hull.
            Piece(new Rectangle(126, 0, 228, 92), torso);
            Piece(new Rectangle(140, 92, 200, 82), torso);
            Piece(new Rectangle(110, 174, 260, 56), torso);
            Piece(new Rectangle(132, 230, 216, 106), torso);

            float pulse = .5f + .5f * MathF.Sin(clock * .19f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 eye = torso.At(Mirror(Eye, side) + Vector2.UnitX * (lean * 4 - wake.X * .07f));
                Glow(eye, 34, 20, new Color(255, 115, 29, 0), .23f + .45f * heat);
                Glow(torso.At(Hub + Vector2.UnitX * (side * 27)), 58, 174, new Color(255, 95, 17, 0),
                    .13f + .37f * heat + .12f * pulse);
            }
            Glow(Hub, 142, 144, new Color(255, 60, 8, 0), .08f + .3f * heat + .26f * open);
            if (open > 0)
            {
                Glow(Hub, 64, 126, new Color(255, 185, 65, 0), (.24f + .18f * pulse) * open);
                for (int side = -1; side <= 1; side += 2)
                    Sparks(torso.At(Mirror(Ember, side)), side, (clock + 7 * side + 22) % 22, open);
            }
            if (flash > 0) Backfire();
        }

        private void Arm(Joint torso, int side, float load, Stroke fired)
        {
            // The shoulder starts the downstroke, the piston drives it home
            // and the heavy cuff swings past centre before the return spring catches.
            float power = fired.Power(side);
            float t = fired.Age;
            float charge = load + power * (1 - Ease(t / 4));
            float kick = power * Ease(t / 5) * (1 - Ease((t - 6) / 9));
            float settle = power * Ease((t - 9) / 6) * (1 - Ease((t - 15) / 8));
            float drift = MathF.Sin(clock * MathHelper.TwoPi / FoundrySalvo.Period + side * 1.45f);
            float drive = 1 - open * .83f;
            float lift = drive * (charge - .65f * kick + .19f * settle);
            Joint shoulder = torso.Bend(Mirror(new Vector2(140, 142), side),
                -side * (.16f * lift + .035f * drift - .07f * open));
            Joint piston = shoulder.Bend(Mirror(new Vector2(84, 166), side),
                -side * (drive * (.44f * charge - .135f * kick + .07f * settle) + .058f * drift));

            float travel = 3 + 4 * drift + (-12 * charge + 31 * kick - 7 * settle) * drive + 15 * open;
            float follow = power * Ease((t - 2) / 5) * (1 - Ease((t - 8) / 10));
            float swing = side * (.055f * drift + (-.25f * charge + .235f * follow - .12f * settle) * drive
                + .1f * open + .08f * flash / 14f);
            Vector2 pin = Mirror(Pin, side);
            Vector2 axis = new(side * .36f, 1);
            Joint fist = new(pin, piston.At(pin + axis * travel), piston.Angle + swing);

            // Chrome strips telescope under the cuff. Their two-pixel overlap
            // prevents daylight through the rod on a diagonal pixel boundary.
            Rectangle rod = Mirror(Rod, side);
            for (float d = travel + 10; d > 0; d -= rod.Height - 2)
                Piece(rod, new Joint(pin, piston.At(pin + axis * d), piston.Angle));
            Piece(Mirror(new Rectangle(38, 160, 72, 38), side), piston);
            Piece(Mirror(Wrist, side), fist);
            Piece(Mirror(Fist, side), fist);

            Piece(Mirror(Stem, side), shoulder);
            Piece(Mirror(new Rectangle(0, 92, 154, 82), side), shoulder);
            // This port rides the armour, unlike the two fixed stacks.
            if (phase == 3 && clock <= 32) Vent(shoulder, side, 2);
            Valve(shoulder, side, fired.Age, load, power);
            Vector2 cuff = fist.At(Mirror(Cuff, side));
            Glow(cuff, 86, 52, new Color(77, 198, 255, 0), drive * .72f * charge);
            Glow(cuff, 88, 56, new Color(255, 151, 55, 0), drive * .86f * kick);
            if (fired.Age < 22) Sparks(cuff, side, fired.Age, power);
        }

        private void Vent(Joint joint, int side, int port)
        {
            int age = FoundrySalvo.VentAge(phase, clock, port);
            if (age is < 0 or >= 22) return;
            Vector2 pipe = port switch { 0 => TallStack, 1 => ShortStack, _ => Grille };
            Vector2 mouth = joint.At(Mirror(pipe, side));
            Color tint = port switch
            {
                0 => new Color(99, 198, 255, 0),
                1 => new Color(255, 163, 60, 0),
                _ => new Color(255, 80, 27, 0)
            };
            float release = 1 - Ease(age / 12f);
            Steam(mouth, side * (port + 2), age, 1.35f, .56f);
            Trail(mouth, new Vector2(-side * (port + 1), 1), (162 + 45 * port) * release, 34,
                tint * (.85f * release));
            if (port > 0) Sparks(mouth, side, age, .82f);
        }

        private void Piece(Rectangle source, Joint joint)
        {
            Vector2 offset = joint.Pivot - source.TopLeft();
            source.Y += row;
            batch.Draw(metal, origin + joint.Position, source, Color.White, joint.Angle, offset, 1f, SpriteEffects.None, 0);
        }

        private void Valve(Joint shoulder, int side, int fired, float load, float power)
        {
            float release = Ease((fired + 1f) / 4) * (1 - Ease((fired - 4f) / 12));
            int lift = (int)MathF.Round(4 * load + (5 + 4 * power) * release + 4 * open);
            Rectangle cap = Mirror(Cap, side), stem = Mirror(Stem, side);
            Vector2 top = stem.TopLeft() - Vector2.UnitY * lift;
            if (lift > 0)
            {
                stem.Y += row;
                batch.Draw(metal, origin + shoulder.At(top), stem, Color.White, shoulder.Angle, Vector2.Zero,
                    new Vector2(1, (lift + 1f) / stem.Height), SpriteEffects.None, 0);
            }
            Piece(cap, new Joint(cap.TopLeft(), shoulder.At(cap.TopLeft() - Vector2.UnitY * lift), shoulder.Angle));
            Vector2 mouth = shoulder.At(top + new Vector2(side < 0 ? 0 : stem.Width, 2));
            Vector2 grille = shoulder.At(Mirror(Grille, side));
            Glow(grille, 110, 78, new Color(87, 209, 255, 0), .88f * load);
            Glow(grille, 106, 84, new Color(255, 114, 34, 0), .85f * power * release + .18f * open);
            if (flare != null && fired < 8)
                batch.Draw(flare, origin + mouth, null, new Color(255, 186, 75, 0) * (power * (1 - Ease(fired / 8f))),
                    shoulder.Angle, flare.Size() / 2, new Vector2(.5f, .28f), SpriteEffects.None, 0);
            if (fired < 22)
                Steam(mouth, side * 3, fired, .68f + .48f * power, .48f + .38f * power);
        }

        private void Steam(Vector2 mouth, int spread, int age, float scale, float opacity)
        {
            bool valve = Math.Abs(spread) > 1;
            Vector2 axis = new Vector2((valve ? .83f : .47f) * spread, -1).SafeNormalize(-Vector2.UnitY);
            Vector2 cross = new(-axis.Y, axis.X);
            float release = valve ? Ease((age + 1) / 4f) * (1 - Ease((age - 5) / 6f)) : 1;
            // A continuous narrow throat bridges the gaps between expanding billows.
            if (release > 0)
            {
                Trail(mouth + axis * 5, -axis, 63 * scale * release, valve ? 26 : 41,
                    new Color(220, 235, 243) * (opacity * release));
            }
            // Stacks emit constantly. Valves expel just one short packet on recoil.
            // Each wisp keeps its own birth phase, including across the time wrap.
            for (int i = 0; i < 6; i++)
            {
                int elapsed = valve ? age - 2 * i : age % 5 + 5 * i;
                float t = elapsed / (valve ? 13f : 30f);
                if (t < 0 || t >= 1) continue;
                float curl = MathF.Sin((age - elapsed) * .47f + 5 * t + spread);
                float diameter = (valve ? 47 + 104 * t : 74 + 126 * t) * scale;
                float distance = (valve ? 134 - 21 * t : 119 - 38 * t) * t;
                Vector2 at = mouth + scale * (axis * distance + cross * (17 * curl * t)
                    + (wake - 28 * t * Vector2.UnitY) * t);
                float alpha = opacity * (1 - Ease(t)) * (valve ? .82f : .67f);
                Glow(at, diameter, diameter * .93f, new Color(146, 164, 182), alpha);
                if ((valve ? i : (age - elapsed) / 5) % 2 == 0)
                    Glow(at + cross * (.13f * curl * diameter), diameter * .68f, diameter * .71f,
                        new Color(229, 241, 247), alpha * .77f);
            }
        }

        private void Exhaust(Joint torso, int side, float heat)
        {
            Vector2 nozzle = torso.At(new Vector2(240 + side * 38, side == 0 ? 310 : 300));
            float flutter = MathF.Sin(clock * .62f + side * 1.75f);
            float length = (side == 0 ? 59 : 41) + flutter * 6 + 11 * heat;
            Vector2 axis = new Vector2(side * .15f + .034f * flutter, 1).RotatedBy(torso.Angle);
            Trail(nozzle + axis * 6, -axis, length * 1.6f, 41, new Color(66, 158, 255, 0) * .82f);
            Trail(nozzle + axis * 4, -axis, length * .91f, 22, new Color(255, 182, 68, 0));
            Glow(nozzle, 54, 51, new Color(255, 113, 26, 0), .71f);
        }

        private void Glow(Vector2 at, float w, float h, Color tint, float amount)
        {
            if (bloom == null || amount < .01f) return;
            batch.Draw(bloom, origin + at, null, tint * amount, 0, bloom.Size() * .5f,
                new Vector2(w / bloom.Width, h / bloom.Height), SpriteEffects.None, 0);
        }

        private void Sparks(Vector2 source, int side, int age, float intensity)
        {
            if (streak == null) return;
            for (int i = 0; i < 4; i++)
            {
                int t = age - i;
                if (t < 0 || t >= 18) continue;
                Vector2 speed = new(side * (1.5f + i * .81f), -4.1f + (i * 3 % 4) * 1.12f);
                Vector2 at = source + speed * t + new Vector2(0, .16f * t * t);
                speed.Y += .32f * t;
                Trail(at, speed, 14 + speed.Length(), 7, new Color(255, 190, 76, 0) * (intensity * (1 - t / 18f)));
            }
        }

        private void Trail(Vector2 at, Vector2 direction, float length, float width, Color color)
        {
            if (streak == null) return;
            batch.Draw(streak, origin + at, null, color, direction.ToRotation(), streak.Size() * new Vector2(.83f, .5f),
                new Vector2(length / streak.Width, width / streak.Height), SpriteEffects.None, 0);
        }

        private void Backfire()
        {
            float strength = flash / 14f;
            Glow(feedback, 82, 82, new Color(255, 184, 79, 0), strength);
            for (int side = -1; side <= 1; side += 2)
                Sparks(feedback, side, 14 - flash, strength);
            if (flash <= 9)
            {
                Glow(Hub, 174, 146, new Color(255, 114, 33, 0), strength);
                Glow(Hub, 72, 72, new Color(255, 184, 79, 0), strength);
            }
        }
    }
}
