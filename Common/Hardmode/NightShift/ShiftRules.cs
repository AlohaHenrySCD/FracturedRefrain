namespace FracturedRefrain.Common.Hardmode.NightShift;

internal static class ShiftRules
{
    internal const int ArcTicks = 90, GridTicks = 72, RivetDamage = 10, SteamDamage = 12;
    internal static bool FinalOrder(int quota, int tags, int marked) => tags == quota - 1 && marked == 0;
    internal static bool BatteryHit(int direction, int hitDirection, bool spent) =>
        !spent && direction != 0 && direction == hitDirection;
    internal static bool Welding(float timer, bool linked) => timer > 0 && linked;
    internal static bool SameReceiver(object bound, object current) => bound != null && ReferenceEquals(bound, current);
    internal static bool ChangeReceiver<T>(ref T bound, T next, ref float progress) where T : class
    {
        if (ReferenceEquals(bound, next)) return false;
        bound = next;
        progress = 0;
        return true;
    }
    internal static int OverloadDirection(float dx) => System.MathF.Abs(dx) < 1f ? 0 : System.Math.Sign(dx);
    internal static int Contact(int baseDamage) => baseDamage * 2 / 3;
    internal const int Arrival = 300, Break = 600;
    internal const int SoloQuota = 12, GroupQuota = 16, CheckoutParts = 2;
    internal static int Interval(int quota) => quota == SoloQuota ? 120 : 90;
    internal static int CrewLimit(int quota) => quota == SoloQuota ? 4 : 5;
    internal static bool DropsPart(int completed) => completed % 2 == 0;
    internal static bool NightLocked(bool direct, bool used) => !direct && used;
    internal static bool Connected(int state, bool pendingTermination) => state == 10 && !pendingTermination;
    internal static int Countdown(int remaining, bool present) =>
        remaining > 0 && present ? remaining - 1 : remaining;
    internal static bool Unlocked(bool met, bool defeated) => met || defeated;
    internal static bool Restore(bool direct, bool nearby, bool alive) => !direct && nearby && alive;
    internal static void Refill(ref int life, int maximum, ref int potionDelay, System.Action clearSickness)
    {
        life = maximum;
        potionDelay = 0;
        clearSickness();
    }
}
