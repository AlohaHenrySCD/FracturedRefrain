using System;
using Microsoft.Xna.Framework;
using Terraria;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

internal static class MagneticField
{
    private static readonly Color Positive = new(255, 88, 28);
    private static readonly Color Negative = new(26, 209, 240);

    internal static void Draw(Projectile pole, Projectile first, Projectile second, bool burst)
    {
        // Use the two neighbours already selected for collision. Only positive poles own links.
        Vector2 at = pole.Center;
        Color tint = pole.ai[0] % 2 == 0 ? Positive : Negative;
        float phase = Math.Clamp((6 - pole.timeLeft) / 5f, 0, 1);
        float time = Main.GlobalTimeWrappedHourly;
        if (first is { active: true }) Link(at, first.Center, time, burst, phase);
        if (second is { active: true }) Link(at, second.Center, time, burst, phase);
        if (burst) Scatter(at, pole.Size * .5f, tint, phase);
        else
        {
            float sweep = (15 - pole.timeLeft % 15) / 15f;
            bool pull = pole.ai[0] == 0;
            float distance = pull ? 1 - sweep : sweep;
            float power = .13f + .16f * MathF.Sin(sweep * MathHelper.Pi);
            Glow(at, 70 - 25 * distance, tint, power);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * MathHelper.TwoPi / 7 + pole.identity + time * .6f;
                Vector2 direction = angle.ToRotationVector2();
                float length = 16 + 140 * distance;
                Vector2 tail = at + direction * length;
                Vector2 head = at + direction.RotatedBy(.04) * (length + (pull ? -13 : 13));
                Streak(tail, head, 8, tint, power);
            }
            if (pole.timeLeft > MachineRules.PoleLife - 7)
                Star(at, 62, tint, (pole.timeLeft - MachineRules.PoleLife + 7) * .08f, time);
        }

        // Catch the light just outside the two shoes, leaving the original 34 px core visible.
        float glint = burst ? .38f - .18f * phase : .24f + .09f * MathF.Sin(time * 7 + pole.identity);
        Vector2 lip = new(2, 6);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shoe = at + new Vector2(18, -3) * side;
            Beam(shoe - lip, shoe + lip, 10, tint, glint);
        }
    }

    private static void Link(Vector2 from, Vector2 to, float time, bool burst, float phase)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length < 1) return;
        Vector2 axis = delta / length;
        Vector2 normal = new(-axis.Y, axis.X);
        float width = burst ? 100 : 22;
        float power = burst ? 1 - .32f * phase : 1;
        // On the 64 px beam the luminous ridge spans about 20 px. Keep its outer edge
        // on the collision strip, with only a faint wash between the two ridges.
        const float ridge = 20f / 64;
        float strand = burst ? 20 : 10;
        float offset = (width - strand * ridge) * .5f;
        Beam(from, to, width / ridge, Color.Lerp(Positive, Negative, .5f), .045f * power);

        int grains = Math.Clamp((int)(length / 55), 2, 10);
        for (int side = -1; side <= 1; side += 2)
        {
            Color tint = side > 0 ? Positive : Negative;
            Vector2 flow = axis * side;
            Vector2 start = side > 0 ? from : to;
            Vector2 edge = normal * (side * offset);
            Beam(start + edge, start + edge + flow * length, strand, tint, (burst ? .19f : .15f) * power);

            // Slow, irregular filings gather inside each ridge. Faster pulses run in opposite directions.
            for (int i = 0; i < grains; i++)
            {
                float drift = time * 1.5f + i * 4.7f + side;
                var (sin, cos) = MathF.SinCos(drift);
                float u = (i + .5f + .24f * sin) / grains;
                Vector2 center = start + flow * (length * u) + edge * (.52f + .3f * cos);
                Vector2 chip = flow * (2 + 2 * u) + normal * sin;
                Beam(center - chip, center + chip, 6, tint, (.14f + .08f * cos) * power);
            }

            int pulses = Math.Clamp((int)(length / 175), 1, 4);
            float sweep = burst ? phase : time * 1.6f % 1;
            float spacing = length / pulses;
            Vector2 root = start + edge * .88f;
            // Clip both ends so a pulse straddling a cycle boundary doesn't pop.
            for (int i = -1; i <= pulses; i++)
            {
                float head = spacing * (i + sweep);
                float tail = Math.Max(0, head - Math.Min(40, spacing * .4f));
                float tip = Math.Min(length, head + Math.Min(10, spacing * .1f));
                if (tip > tail) Beam(root + flow * tail, root + flow * tip, strand, tint, .2f * power);
            }
        }
    }

    private static void Scatter(Vector2 at, Vector2 half, Color tint, float phase)
    {
        float lift = MathF.Sqrt(phase);
        // The soft ring peaks near r=102 on a 256 px texture. Keep it inside the square.
        // Four overlapping washes and echoes add at most 30% to the broad interior.
        Ring(at, half.X * (.24f + .67f * lift) * (256f / 102), tint, .08f - .055f * phase);
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        {
            Vector2 corner = new((half.X - 1.5f) * x, (half.Y - 1.5f) * y);
            Vector2 tip = at + corner;
            float power = .36f - .13f * phase;
            Beam(tip - Vector2.UnitX * (x * (24 - 10 * lift)), tip, 10, tint, power);
            Beam(tip - Vector2.UnitY * (y * (13 + 9 * lift)), tip, 10, tint, power);

            // Flakes move through the interior while the four corner marks stay put.
            Vector2 flake = at + corner * (.18f + .73f * lift);
            Vector2 slant = new(x * 12, y * 5);
            Beam(flake - slant, flake, 8, tint, power * .72f);
            Beam(flake - new Vector2(x * 3, y * 17), flake - new Vector2(x * 6, y * 8), 6, tint, power * .48f);
        }
    }
}
