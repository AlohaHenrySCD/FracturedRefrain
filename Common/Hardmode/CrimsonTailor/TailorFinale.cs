using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    private static void DrawTremor(SpriteBatch batch, Vector2 center, Blade blade, int side, int tick, float opacity)
    {
        // As the right shoulder catches, a reflection skips down the steel.
        // The second blade answers a few frames later. Keep both hilts still.
        int t = tick + (side > 0 ? 26 : 21);
        float light = opacity * Hold(t, 0, 5, 9, 21);
        if (light <= 0) return;
        float wave = MathF.Sin(t * 1.31f);
        float u = .16f + .68f * Ramp(t, 0, 18) + .04f * wave;
        Vector2 normal = (blade.Angle + MathHelper.PiOver2).ToRotationVector2();
        Vector2 glint = center + Vector2.Lerp(blade.Pin, blade.Tip, u)
            + normal * (3.8f * MathF.Sin(MathHelper.Pi * u) + wave * light);
        Color tint = side > 0 ? Ice : new Color(255, 179, 117, 0);
        Fleck(batch, glint, 4, 30 + 10 * wave, tint * light, blade.Angle + MathHelper.PiOver2);
        Flare(batch, glint, 47 + 11 * wave, tint * (light * (.75f + .25f * wave)), blade.Angle);
    }

    private static Blade FallingBlade(int side, Blade held, int tick)
    {
        int release = side > 0 ? 0 : 5;
        int age = tick - release;
        if (age <= 0) return held;

        // The NPC has stopped. Reconstruct the last two poses even on a
        // late join, then spin each blade about its own centre of mass.
        static Vector2 Balance(Blade edge) => Vector2.Lerp(edge.Pin, edge.Tip, .22f);
        Blade start = ReleasePose(side, release);
        Blade before = ReleasePose(side, release - 1);
        Vector2 mass = Balance(start);
        Vector2 velocity = mass - Balance(before);
        float spin = MathHelper.WrapAngle(start.Angle - before.Angle);
        Vector2 fall = velocity * age + Vector2.UnitY * (.48f * age * age);
        return new Blade(mass + fall + (start.Pin - mass).RotatedBy(spin * age), start.Angle + spin * age);
    }

    private static void DrawCrackle(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 nape, float tilt, float fade)
    {
        int tick = boss.Phase == Act.Shatter ? boss.Tick : boss.Tick - TailorRules.Weave;
        if (tick < TailorRules.Arrival - TailorRules.Weave) return;

        // Hairline fractures spread from the existing central seam. Put a
        // narrow violet shadow under the moving light on the white glaze.
        void Split(int start, float height, Vector2 first, Vector2 kink, Vector2 last)
        {
            int age = tick - start;
            if (age < 0) return;
            Vector2 a = nape - Vector2.UnitY.RotatedBy(tilt) * height;
            Vector2 rim = Vector2.UnitX.RotatedBy(tilt) * .85f;
            Color shadow = new Color(54, 25, 83) * (.94f * fade);
            Color glow = Color.Lerp(new Color(255, 163, 94, 0), Ice, Ramp(age, 4, 10))
                * (fade * (1 - .68f * Ramp(age, 6, 13)));
            void Chip(Vector2 step, int delay)
            {
                float u = Ramp(age, delay, delay + 2);
                if (u <= 0) return;
                Vector2 b = a + step.RotatedBy(tilt) * u;
                Yarn(batch, a, b, 2.2f, shadow);
                Yarn(batch, a + rim, b + rim, 1.1f, glow);
                a = b;
            }
            Chip(first, 0);
            Chip(kink, 2);
            Chip(last, 4);
            if (age < 10)
                Flare(batch, a, 16, glow * (1 - Ramp(age, 4, 10)), tilt);
        }

        Split(TailorRules.Arrival - TailorRules.Weave, 18, new(-5, -3), new(1, -3), new(-3, -3));
        Split(0, 21, new(4, 3), new(1, -2), new(5, 2));
        Split(11, 13, new(-3, -2), new(-2, 4), new(-3, -1));
        Split(19, 13, new(4, 1), new(-1, 4), new(3, 1));
    }
}
