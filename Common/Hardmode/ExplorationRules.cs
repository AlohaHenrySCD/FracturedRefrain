using System;

namespace FracturedRefrain.Common.Hardmode;

internal static class ExplorationRules
{
    internal const int MaxRefractions = 2;
    internal static bool CanRefract(int depth) => depth < MaxRefractions;
    internal static int EyeTarget(int eye, int count, int round) =>
        count == 0 ? -1 : round == 3 ? 0 : eye % Math.Min(count, 5);
    internal static bool RingCarrier(int eye, int round) => round == 3 && eye == 2;

    // Shared only by the owner-side rays of one cast. Cap raw damage before defense and crits.
    internal sealed class BeamCast(int damage, int npcSlots)
    {
        private readonly int[] spent = new int[npcSlots];
        private int cap;

        internal int RayDamage(int depth)
        {
            int ray = depth == 0 ? damage : (int)(damage * (depth == 1 ? .7f : .8f));
            cap = Math.Max(cap, depth == 0 ? ray : ray * 3);
            return ray;
        }

        internal bool CanHit(int target) => spent[target] < cap;
        internal int Take(int target, int ray)
        {
            int allowed = Math.Min(ray, cap - spent[target]);
            spent[target] += allowed;
            return allowed;
        }
    }

    internal static bool ClaimShieldHeal(ref bool pending, int life, bool dead)
    {
        bool heal = pending && life > 0 && !dead;
        pending = false;
        return heal;
    }

    internal static bool LaunchScythe(ref int cooldown)
    {
        if (cooldown > 0) return false;
        cooldown = 16;
        return true;
    }

    internal static int Beat(int previous, ulong gap) => gap > 42 ? 1 : previous % 3 + 1;
    internal static int Grow(int buds) => Math.Min(4, buds + 1);
    internal static void Recharge(ref int layers, ref int ticks)
    {
        if (layers < 3 && ++ticks >= 360)
        {
            ticks = 0;
            layers++;
        }
    }
}
