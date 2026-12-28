using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// Created only from FactoryHazard.PreDraw. All coordinates are screen-relative.
internal readonly struct FurnaceCrossBrush
{
    private const float Inner = FoundrySalvo.CrossHub, Span = FoundrySalvo.CrossReach - Inner;
    private readonly int age;
    private readonly bool live, braking;
    private readonly FoundryBrush brush;

    internal FurnaceCrossBrush(int type, int age, bool live, bool braking)
    {
        this.age = age;
        this.live = live;
        this.braking = braking;
        brush = new(type);
    }

    internal void DrawArm(Vector2 center, Vector2 axis, int arm)
    {
        Vector2 root = center + axis * Inner;
        Vector2 tangent = new(axis.Y, -axis.X);
        float angle = axis.ToRotation();
        // Grey steam rolls behind the jaws. All four nozzles stop at the hub.
        for (int i = 0; i < 4; i++)
        {
            float phase = age * .055f + arm * 1.7f + i * 2.3f;
            Vector2 start = root + axis * (24 + 206 * i + 22 * MathF.Sin(phase))
                + tangent * (14 * MathF.Cos(phase));
            brush.Trail(start, angle, 256, 72 + 18 * MathF.Sin(phase), new Color(118, 155, 174, 110) * .36f);
        }

        // Twelve cold notches fill in sequence. Their centre never shifts off
        // the fire's axis, and both extreme ends are marked from the first tick.
        const float pitch = Span / 12;
        if (!live)
        {
            brush.Band(root, angle, Span, 4, new Color(27, 30, 44) * .8f);
            for (int i = 0; i < 12; ++i)
            {
                Vector2 a = root + axis * (pitch * i);
                float pressure = Math.Clamp((age - i * 4) * .25f, 0, 1);
                brush.Sight(a, a + axis * (pitch * (.4f + .5f * pressure)), pressure);
            }
            brush.Band(root + axis * (Span - 5), angle, 5, 12, Color.LightSteelBlue);
            return;
        }

        // A continuous burn with moving, overlapping flame tips. Leave the
        // centre opaque enough to read on both lava and the daytime sky.
        brush.Braid(root, angle, Span, 16, new Color(78, 32, 32));
        brush.Braid(root, angle, Span, 12, braking ? new Color(236, 40, 26) : new Color(224, 78, 23));
        for (int i = 0; i < 12; ++i)
        {
            float cycle = age * .23f - i * 1.1f + arm * 3;
            Vector2 start = root + axis * (pitch * i);
            float flutter = MathF.Sin(cycle);
            brush.Trail(start, angle, Math.Min(pitch * 1.6f, Span - pitch * i),
                32 + flutter * 9, new Color(238, 107, 27, 0) * .8f);
            float offset = 8 + 6 * MathF.Cos(cycle);
            brush.Band(start + axis * offset, angle, 54 + flutter * 8, 4 + flutter,
                new Color(255, 184, 77) * .92f);
        }
        if (braking)
        {
            Filings(center, arm);
            Arrows(center, axis, tangent);
        }
    }

    private void Filings(Vector2 center, int arm)
    {
        for (int i = 0; i < 8; i++)
        {
            int elapsed = (age + i * 3 + arm * 2) % 8;
            int release = age - elapsed;
            if (release < EngineerCycle.Reversal - EngineerCycle.ReverseWarning) continue;
            // Freeze each release point. Offsetting the current axis would drag
            // the outer filings forward faster than they can fly backwards.
            Vector2 radial = (EngineerCycle.CrossAngle(release, true) + arm * MathHelper.PiOver2).ToRotationVector2();
            Vector2 back = new(radial.Y, -radial.X);
            Vector2 origin = center + radial * (146 + i * 112 + 18 * MathF.Sin(release + i));
            float speed = 6 + i % 4;
            brush.Trail(origin + back * (speed * elapsed), back.ToRotation(), 22 + speed, 10,
                new Color(255, 183, 72, 0) * (1 - elapsed * elapsed / 64f));
        }
    }

    private void Arrows(Vector2 center, Vector2 axis, Vector2 tangent)
    {
        for (int distance = 200; distance < 960; distance += 240)
        {
            Vector2 tip = center + axis * distance + tangent * 48;
            float flash = 1 - (age + distance / 240) % 8 / 8f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 tail = tip - tangent * 24 + axis * (side * 16);
                Vector2 delta = tip - tail;
                float angle = delta.ToRotation();
                brush.Band(tail, angle, delta.Length(), 10, new Color(35, 19, 18));
                brush.Band(tail, angle, delta.Length(), 6, Color.Lerp(Color.Gold, Color.LightYellow, flash));
            }
        }
    }
}
