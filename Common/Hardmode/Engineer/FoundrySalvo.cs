using System;
using FracturedRefrain.Common.Projectiles;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// The launch vector stays unchanged in SyncProjectile. Its length is the rated
// speed, so even a late joiner can recover the round without another AI field.
internal enum Round { SlagCW = 8, SlagCCW = 9, Steel = 10, Prism = 11, ForgeLeft = 12, ForgeRight = 13 }

internal static class FoundrySalvo
{
    internal const int Period = 108, Warning = 22, Duration = 145, PrismLock = 76;
    internal const int RailGap = 70, RailReach = 1280, CrossHub = 96, CrossReach = 1020;

    internal static int Beat(int phase, int clock) => (phase, clock % Period) switch
    {
        (1 or 2 or 3, 1) => 1,
        (1, 33) or (2, 40) or (3, 25) => 2,
        (3, 49) => 3,
        _ => 0
    };

    internal static int Pairs(int phase) => phase switch { 1 => 4, 2 => 6, _ => 5 };

    // One, two, then three pairs of pressure ports. This is the phase clock,
    // not the repeating salvo clock. A restart also has to vent the hull.
    internal static int VentAge(int phase, int clock, int port) =>
        port < phase ? clock - 1 - port * 5 : -1;

    // Angles relative to the locked target. Omit the central pair of a
    // fourteen-spoke wheel in phase two. In phase three both jaws close in.
    internal static (Round round, float offset) Lane(int phase, int beat, int side, int pair) =>
        phase switch
        {
            1 => (Round.Steel, (beat == 1 ? -.34f : .34f) + side * (.34f + pair * .26f)),
            2 => (beat == 1 ? Round.SlagCW : Round.SlagCCW,
                (beat == 1 ? -.30f : .30f) + side * (1.5f + pair) * MathF.Tau / 14),
            _ => (side < 0 ? Round.ForgeLeft : Round.ForgeRight,
                (beat - 2) * .32f + side * (.58f + pair * .28f))
        };

    internal static Round FromSpeed(float speed) => (Round)(int)MathF.Round(speed);

    // Single polar path for the cold sights, moving hitbox and wake. The first
    // 22 ticks feed the cold blanks out to the muzzle with no contact damage.
    internal static (float radius, float bend) Path(Round round, int age)
    {
        if (age <= Warning) return (CrossHub * Math.Max(0, age) / (float)Warning, 0);
        // Keep the synced speed tag and cold feed intact. Compress only the live path,
        // including the angular progression, so the advertised curves stay put.
        float t = (age - Warning) * BossPace.Speed;
        float distance = (int)round * t;
        float bend = 0;
        switch (round)
        {
            case Round.Steel:
                distance -= Math.Min(20, t) * (4 - .10f * Math.Min(20, t));
                break;
            case Round.SlagCW:
            case Round.SlagCCW:
                bend = (round == Round.SlagCW ? 1 : -1) * .60f * Ease(t / 54f);
                break;
            case Round.ForgeLeft:
            case Round.ForgeRight:
                // Slow ignition, then a kick as the two banks pinch together.
                distance -= Math.Min(16, t) * 6;
                bend = (round == Round.ForgeLeft ? 1 : -1) * .28f * Ease(t / 32f);
                break;
        }
        return (CrossHub + distance, bend);
    }

    private static float Ease(float x) => x >= 1 ? 1 : x * x * (3 - 2 * x);
}
