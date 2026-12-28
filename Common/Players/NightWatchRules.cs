namespace FracturedRefrain.Common.Players;

internal static class NightWatchRules
{
    internal const int NormalLimit = 3;
    internal const int KaltonDamage = 36;
    internal const float EncoreMultiplier = 1.2f;

    internal static int OpeningDamage(float summonDamage) =>
        System.Math.Max(1, (int)System.MathF.Round(summonDamage * EncoreMultiplier));

    internal static float SlotBudget(float free, bool encore) =>
        encore ? free : System.Math.Min(free, NormalLimit);

    internal const byte Protection = 18;

    internal static byte Remaining(uint until, uint now)
    {
        uint ticks = unchecked(until - now);
        return ticks <= Protection ? (byte)ticks : (byte)0;
    }

    internal static bool Revives(uint seed, int owner, int identity, ushort breaks)
    {
        uint key = seed ^ (uint)owner << 24 ^ (uint)identity << 8;
        key = unchecked(key + 0x9e3779b9u * breaks);
        key = unchecked((key ^ (key >> 16)) * 0x7feb352du);
        key = unchecked((key ^ (key >> 15)) * 0x846ca68bu);
        return (key ^ (key >> 16)) % 10 < 7;
    }

    // One paid slot, a temporary encore slot, or retire this Kalton.
    internal static int AssignSlot(ref float available, bool encore)
    {
        if (available < 1)
            return encore ? 0 : -1;
        available--;
        return 1;
    }
}
