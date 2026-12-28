using System;
using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using FracturedRefrain.Common.Hardmode.Engineer;

namespace FracturedRefrain.Common.Visuals;

internal static class BattleSkyRules
{
    // Read the synced act, including its entry frames. A large hit can put Cross at 30% life.
    internal readonly record struct Curtain(float Opening, float Crossing, float Falling,
        float Tension, float Slack, float Part);

    internal static Curtain Drapery(Act act, int tick, int brokenAt)
    {
        float opening = act switch
        {
            Act.Hunt => 1f,
            Act.Cross => Ease(-tick / (float)TailorRules.Turn),
            _ => 0f
        };
        float falling = act switch
        {
            Act.Cage => Ease(tick / 30f),
            Act.Curtain or Act.Shatter => 1f,
            _ => 0f
        };
        int recoil = Math.Min(TailorRules.Recoil, TailorRules.Weave - brokenAt);
        float slack = act switch
        {
            Act.Stitch when brokenAt >= 0 => Ease((tick - brokenAt) / 14f),
            // A knot broken just before the deadline has less than the usual recoil.
            Act.Stunned => Ease((tick + recoil) / 14f) *
                Ease((TailorRules.StunDuration - tick) / (float)(TailorRules.StunDuration - TailorRules.Reattach)),
            _ => 0f
        };
        float tension = act switch
        {
            Act.Stitch or Act.Curtain => Ease(tick / (float)TailorRules.Weave) * (1f - slack),
            Act.Stunned => 1f - Ease((tick + recoil) / 14f),
            Act.Sever => 1f - Ease(tick / 15f),
            Act.Shatter => 1f,
            _ => 0f
        };
        float part = act == Act.Shatter ? Ease(tick / 36f) : 0f;
        return new(opening, 1f - opening - falling, falling, tension, slack, part);
    }

    // Two currents trade places up each wing. Loose pieces accelerate down separate paths.
    // Return normalized coordinates and the tangent so the tails follow the curves.
    internal static (float Edge, float Y, float Dx, float Dy) ThreadPath(
        Curtain cue, bool loose, int index, float age, float seed)
    {
        float swing = loose ? .032f : (index % 4 < 2 ? .052f : -.052f) * (1f - .65f * cue.Tension);
        float angle = age * 8f + (loose ? index * 3.1f : index % 2 * 1.4f);
        float edge = .09f + swing * MathF.Sin(angle) + (seed - .5f) * (loose ? .106f : .016f)
            - .035f * cue.Tension - .2f * cue.Part;
        float y = loose ? .035f + age * (.29f + .74f * age) : 1f - age + .15f * cue.Slack;
        return (edge, y, 8f * swing * MathF.Cos(angle), loose ? .29f + 1.48f * age : -1f);
    }

    internal static float Heat(int phase, int clock) => phase switch
    {
        2 => .5f * Ease(clock / 32f),
        3 => .5f + .5f * Ease(clock / 32f),
        _ => 0f
    };

    internal static (float Age, float Pressure) Vent(int phase, int clock, int port)
    {
        int age = FoundrySalvo.VentAge(phase, clock, port);
        return age is < 0 or >= 30 ? default : (age / 30f, Ease(age / 5f) * (1f - Ease((age - 5f) / 25f)));
    }

    // Vents on the inner towers stay in shot even when the outer stacks are cropped.
    internal static (int X, int Y) Mouth(int port, bool left) => port switch
    {
        0 => left ? (291, 464) : (1375, 437),
        1 => left ? (335, 415) : (1375, 292),
        _ => left ? (292, 552) : (1384, 544)
    };

    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static bool CameraCut(float dx, float dy, int width, int height) =>
        Math.Abs(dx) > width * .5f || Math.Abs(dy) > height * .5f;

    // null means no scene. If the kind changes, finish fading the old plate before accepting its replacement.
    internal static (float Opacity, bool TakeNext, bool Activate) Advance(
        float opacity, bool? currentVelvet, bool? nextVelvet, float light, bool newFirmament)
    {
        bool takeNext = nextVelvet.HasValue && (!currentVelvet.HasValue || currentVelvet == nextVelvet);
        opacity = Math.Min(light, opacity + (takeNext ? 1f / 48f : -1f / 36f));
        if (opacity <= 0.000001f)
            return default;
        return (opacity, takeNext, !currentVelvet.HasValue || newFirmament);
    }

    internal static (int X, int Y, int Width, int Height) Cover(int viewWidth, int viewHeight,
        int imageWidth, int imageHeight, bool velvet, float panX, float panY)
    {
        // Cover both dimensions and reserve 2.5% on each edge for up to 2% of camera drift.
        float scale = 1.05f * Math.Max(viewWidth / (float)imageWidth, viewHeight / (float)imageHeight);
        int width = (int)MathF.Ceiling(imageWidth * scale);
        int height = (int)MathF.Ceiling(imageHeight * scale);
        int x = (int)MathF.Round((viewWidth - width) * .5f - viewWidth * .02f * panX);
        // Hold the upper hem through 21:9. Beyond that lift the bright fringe out of the fighting space.
        float lift = Math.Clamp((height - 1.42f * viewHeight) * .25f, 0f, height * .08f);
        float top = velvet ? -viewHeight * .025f - lift : (viewHeight - height) * .5f;
        int y = (int)MathF.Round(top - viewHeight * .02f * panY);
        return (x, y, width, height);
    }
}
