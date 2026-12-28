using System;

namespace FracturedRefrain.Common.Hardmode;

internal static class FoundryRules
{
    internal const int Duration = 600, Recharge = 840, Defense = 12;
    internal const float Melee = .32f, Speed = .18f, Pride = .28f, Taken = 1.15f, Gluttony = .12f;
    internal const int Pierce = 14, GreedCrit = 20;
    internal const float ManaPenalty = .2f;
    internal const int Faces = 5;
    internal const float CriticalDamage = .25f, Tempo = .18f, Flight = .20f, Guard = .15f;
    internal const int ArmorPierce = 15;
    internal static bool CanRefit(byte current, byte next) => next <= 3 && current != next;
    internal static int Reduced(int value) => value <= 0 ? 0 : Math.Max(1, (int)(value * .65));
    internal static bool ReleaseWave(float progress, float heat) => progress >= .55f && heat <= -4;
    internal static bool Threat(bool boss, float townNPCs, bool visible) => boss || (townNPCs < 3 && visible);
    internal static int Hunger(int ticks, bool combat) => combat ? ticks + 1 : 0;
    internal static int Drain(int life, int ticks) =>
        life > 0 && ticks >= 210 && (ticks - 210) % 60 == 0 ? Math.Max(1, life - 8) : life;
}
