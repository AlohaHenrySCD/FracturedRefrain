using System;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

internal static class AccessoryRules
{
    internal const int FilmCooldown = 108, FilmWindow = 60, Steps = 90;
    internal const int LadderRange = 16 * 16, HoneyRange = 24 * 16, SkyRange = 36 * 16;

    internal static int PathSteps(float distance) => Math.Max(1, (int)Math.Ceiling(distance / 4));

    internal static bool InRange(float distanceSquared, int radius) => distanceSquared <= radius * radius;

    internal static float Protection(bool wearer, bool linked) => linked ? .09f : wearer ? .04f : 0;

    internal static bool CanAbsorb(int life, int max, int delay) =>
        delay == 0 && life > 0 && life * 100 < max * 35;

    internal static int RemainingDamage(int damage) => Math.Max(0, damage - 110);

    internal static bool Braked(float previous, float current) =>
        Math.Abs(previous) >= 3 && (Math.Abs(current) <= 1 || previous * current < 0);

    // Each player owns both charges. Changing partners cannot replenish either.
    internal struct AirJumps
    {
        private bool personal, shared;

        internal bool Spend(bool ladder, bool nearby)
        {
            if (ladder && !personal)
                personal = true;
            else if (nearby && !shared)
                shared = true;
            else
                return false;
            return true;
        }
    }
}
