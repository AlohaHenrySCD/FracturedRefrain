namespace FracturedRefrain.Common.Hardmode;

internal static class CoastRules
{
    internal const int GuardCooldown = 90, GuardWindow = 18, Immunity = 30, Lockout = Immunity + 6;
    internal static bool CanParry(int remaining, bool immune, int lockout) =>
        remaining > GuardCooldown - GuardWindow && !immune && lockout == 0;

    internal static bool ReplaceAnchor(int live) => live >= 3;

    internal static bool Cross(ref int crossings)
    {
        if (++crossings < 3) return false;
        crossings = 0;
        return true;
    }

    internal static void Recharge(ref int pearls, ref int ticks)
    {
        if (pearls >= 3 || ++ticks < 210) return;
        ticks = 0;
        pearls++;
    }

    internal static bool Spend(ref int pearls)
    {
        if (pearls <= 0) return false;
        pearls--;
        return true;
    }

    internal static int ExtraSteps(int tick, int updates) =>
        (tick + 1) * updates * 3 / 20 - tick * updates * 3 / 20;
}
