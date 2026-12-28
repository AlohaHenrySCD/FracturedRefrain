using System;

namespace FracturedRefrain.Common.Hardmode.Foundry;

internal static class FoundryCombatRules
{
    internal const int Duration = 45 * 60, Integrity = 5, QuenchTicks = 3 * 60;
    internal const int JamTicks = 90, ConfusionTicks = 120;
    internal const int Hammer = 22, Rain = 17, Blast = 19, Spear = 18, Spill = 14;

    // Spawns use wall time. Skipping forge time never skips or repeats a scheduled wave.
    internal static bool ValveDue(int age) => age >= 300 && (age - 300) % 480 == 0;

    internal static bool Quench(ref float owner, int core, ref float elapsed, ref float health)
    {
        if (owner != core || elapsed >= Duration || health <= 0) return false;
        owner = -1;
        elapsed = Math.Min(Duration, elapsed + QuenchTicks);
        health = Math.Min(Integrity, health + 1);
        return true;
    }

    internal static int GearImpact(int kind) => Windup + Travel + (kind == 2 ? Fuse : 0);
    internal const int Windup = 36, Travel = 60, Fuse = 42;
    internal static bool TankHit(int direction, int hitDirection, bool spent) =>
        !spent && direction != 0 && hitDirection == direction;
    internal static bool Whistling(float age) => age is >= 210 and < 270;
    internal static int Recovery(bool caughtPlayer) => caughtPlayer ? 32 : JamTicks;

    // Keep the low bit even during a reversal so summoned units never acquire loot.
    internal static int Order(int current, int ticks) => ticks * 2 + (current & 1);
}
