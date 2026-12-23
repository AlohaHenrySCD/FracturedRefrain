using System;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// The renderer samples the projectile clock directly, including on late join.
internal readonly record struct HaloTiming(int Age, int Warning, int Duration)
{
    internal bool Visible => Age > 0 && Age <= Duration;
    internal float Charge => Math.Clamp(Age / (float)Warning, 0, 1);
    internal int Flight => Math.Max(0, Age - Warning);
    internal float FanBurst => Math.Clamp((Flight - 1) / 12f, 0, 1);
    internal float HammerFall(int impact) => Math.Clamp(Flight / (float)(impact - Warning), 0, 1);
    internal float Shock(int impact) => Math.Clamp((Age - impact) / 18f, 0, 1);
    internal static float Vent(EngineerCycle cycle) =>
        cycle.Tick < 0 ? Math.Clamp((cycle.Overload + cycle.Tick) / 32f, 0, 1) : 1;
}
