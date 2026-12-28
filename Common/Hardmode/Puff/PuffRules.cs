namespace FracturedRefrain.Common.Hardmode.Puff;

internal static class PuffRules
{
    internal const int Life = 13000, Contact = 42, Normal = 24, Heavy = 35;
    internal const int RingTicks = 14, JetTicks = 30;
    internal const int Grace = 15, Stun = 210, Gap = 76;
    internal static int Phase(int life, int max) => life * 100 <= max * 25 ? 3 : life * 100 <= max * 60 ? 2 : 1;
    internal static bool Window(int age, int duration) => age >= duration - Grace && age <= duration + Grace;
    internal static bool Claim(int player, int receiver, ulong tick, ref ulong lastCatch)
    {
        if (player == receiver || lastCatch == tick) return false;
        lastCatch = tick;
        return true;
    }
    internal static int Multiplier(bool relay) => relay ? 2 : 1;
    internal static bool Bound(bool playing, int slot, int match, float owner, float instance) =>
        playing && slot == owner && match == instance;
    internal static bool InsideGap(float top, float bottom) => top >= -Gap && bottom <= Gap;
    internal static bool AcceptShot(bool fake, bool minion, bool sentry, bool minionShot, bool sentryShot) =>
        !fake || !(minion || sentry || minionShot || sentryShot);

    internal static bool Retreat(bool occupied, ref int emptyTicks)
    {
        emptyTicks = occupied ? 0 : emptyTicks + 1;
        return emptyTicks >= 120;
    }

    internal static bool Fake(int phase) => phase == 2;

    // Draw the route after movement. On the frame a ring is crossed, aim
    // for the next one while the wake still belongs to the completed leg.
    internal static (int Passed, int Wake) RingCue(int elapsed, int leg) =>
        elapsed <= 0 ? (0, 0) : (elapsed / leg, 1 + (elapsed - 1) % leg);

    internal const int SurgeTime = 30;
    internal static int Surge(int previousPhase, int phase, int remaining) =>
        previousPhase > 0 && previousPhase < phase ? SurgeTime : System.Math.Max(0, remaining - 1);
}
