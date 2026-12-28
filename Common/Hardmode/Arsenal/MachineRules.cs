using System;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

internal static class MachineRules
{
    internal const int Rivets = 18, Residence = 360, PoleLife = 480, RushCooldown = 150;
    internal const int FactoryDamage = 88, SalvoInterval = 90;
    internal const int RivetInterval = 9, GunInterval = 25, DroneInterval = 18;
    internal const float OverclockSpeed = 1.25f, Cannon = 1.5f, Ray = 2f;
    internal static float Gun(int slots) => .15f + .25f * slots;
    internal static bool Swing(int before, int after, bool melee, int damage) =>
        after > before && melee && damage > 0;

    internal static bool EvictRivet(int count) => count >= Rivets;
    internal static int Overclock(int count) => count >= 10 ? 180 : 0;
    internal static float Burst(int count) => Math.Min(count, 8) * .7f;
    internal static bool ReplacePole(int same) => same >= 2;
    internal static bool Detonate(bool near, int same, int opposite) => near && same > 0 && opposite > 0;
    internal static int Bees(int slots, bool active) => active && slots >= 3 ? 2 : 0;
    internal static bool Salvo(int slots) => slots >= 5;
    internal static int Pressure(int current, bool hurt) => Math.Min(100, current + (hurt ? 35 : 10));
    internal static bool Chain(int mode, bool spent) => mode == 1 && !spent;
    internal static bool Charged(int hits) => hits >= 4;
}
