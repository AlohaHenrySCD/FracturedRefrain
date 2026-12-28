using System;

namespace FracturedRefrain.Common.Hardmode.Engineer;

internal enum Unit { Bee, Hammer, Prism, Welder }

internal static class EngineerCycle
{
    internal const int RivetDamage = 26, ArcDamage = 35, RailDamage = 38, HammerDamage = 38,
        FenceDamage = 39, CrossDamage = 40;
    internal const float Pursuit = 1.15f;
    internal const int Impact = 140, Dive = Impact - 14, Lock = Dive - 44;
    internal const int Hull = 42000, MaxUnits = 6, MaxShots = 96;
    internal const int Stun = 90, Expose = 150, Reversal = 120, ReverseWarning = 24;
    internal const int Retreat = 900, FenceHalfWidth = 960, FenceWarmup = 90;

    internal static int Scale(int life, float balance, float adjustment) =>
        (int)MathF.Round(life * .72f * balance * adjustment);

    internal static int Life(Unit unit) => unit switch
    {
        Unit.Bee => 1500, Unit.Hammer => 2550, Unit.Prism => 1950, _ => 1750
    };

    // Round down to the first whole HP that satisfies the phase comparison.
    private static int Gate(int phase, int maximum) =>
        (int)(maximum * (phase switch { 1 => 70L, 2 => 35L, _ => 0L }) / 100);

    internal static int Feedback(int phase, int life, int maximum, Unit unit)
    {
        float fraction = unit switch { Unit.Bee => .03f, Unit.Hammer => .05f, _ => .04f };
        int damage = (int)MathF.Round(maximum * fraction);
        return Math.Min(damage, Math.Max(0, life - Gate(phase, maximum)));
    }

    internal static int Phase(int life, int maximum) =>
        life <= Gate(2, maximum) ? 3 : life <= Gate(1, maximum) ? 2 : 1;

    internal static int NextPhase(int phase, int life, int maximum) =>
        Phase(life, maximum) > phase ? phase + 1 : phase;

    // The first empty tick clears the field, but the same encounter can resume for 15 seconds.
    internal static bool ClearField(int phase, int nextPhase, int absent) =>
        absent == 1 || absent == 0 && nextPhase > phase;

    internal static int OutsideTicks(int previous, bool live, bool present, float distance) =>
        live && present && Math.Abs(distance) > FenceHalfWidth ? previous + 1 : 0;

    internal static bool FenceHits(int outside) => outside > 45;

    internal static Unit? Wave(int phase, int clock)
    {
        int period = phase switch { 1 => 600, 2 => 720, _ => 480 };
        return (phase, clock % period) switch
        {
            (1, 30) or (2, 360) or (3, 96) => Unit.Bee,
            (1, 330) or (2, 540) or (3, 138) => Unit.Hammer,
            (2 or 3, 18) => Unit.Prism,
            (2, 165) or (3, 60) => Unit.Welder,
            _ => null
        };
    }

    internal static int Capacity(Unit unit) => unit is Unit.Bee or Unit.Prism ? 2 : 1;
    internal static bool CanDeploy(int total, int count, Unit unit, int occupied, int limit) =>
        total < MaxUnits && count < Capacity(unit) && occupied < limit - 12;

    internal static bool CanFire(int shots, int occupied, int limit) =>
        shots < MaxShots && occupied < limit - 64;

    internal static bool Owns(int slot, int encounter, float owner, float stamp) =>
        encounter > 0 && owner == slot && stamp == encounter;

    internal static bool WarnReverse(int age, bool master) =>
        master && age >= Reversal - ReverseWarning && age < Reversal;

    internal static float CrossAngle(int age, bool master)
    {
        int sweep = master && age > Reversal ? Reversal * 2 - age : age;
        return .28f + Math.Max(0, sweep - 48) * .013f;
    }
}
