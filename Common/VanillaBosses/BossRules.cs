using System;
using System.Collections.Generic;

namespace FracturedRefrain.Common.VanillaBosses;

// Inputs to vanilla SetDefaults, before seed, mode and player scaling.
internal static class BossRules
{
    internal const float MoveSpeed = 1.15f;
    internal const float ShotDamage = 1.25f;
    internal const int SlimeLife = 2824, EyeLife = 3766, SegmentLife = 192, BrainLife = 2879;
    internal const int BeeLife = 5244, DeerclopsLife = 8400, SkullLife = 5882, WallLife = 14118;
    internal const int QueenLife = 23530, DestroyerLife = 103530, PrimeLife = 40157;
    internal const int RetinazerLife = 25726, SpazmatismLife = 29490, PlanteraLife = 54454;
    internal const int GolemLife = 34511, GolemHeadLife = 26353, FistLife = 8784, BetsyLife = 60000;
    internal const int SaucerCoreLife = 12000, TurretLife = 6000, CannonLife = 4200;
    internal const int DukeLife = 63710, EmpressLife = 88740, CultistLife = 53333;
    internal const int CoreLife = 64000, MoonHeadLife = 57098, HandLife = 32000;

    internal const int PerchLimit = 120;
    internal static int PerchTicks(int ticks, float dx, float dy) =>
        Math.Abs(dx) <= 224 && dy <= -160 ? ticks + 1 : 0;
    internal static float DestroyerScale(int count) => count <= 1 ? 1f : count == 2 ? .6f : .35f;

    internal static bool Enabled(bool configured, bool calamity, bool souls) =>
        configured && !calamity && !souls;

    internal static bool BelowHalf(int life, int max) => life * 2 < max;
    internal static bool FinishedRush(int previous, float phase, float move) =>
        phase == 3 && move == 0 && previous is 3 or 4;
    internal static bool DropBubble(int dashTick) => dashTick is 2 or 10 or 18;

    internal const int PierceWindow = 15;
    internal static float PierceScale(int distinctSegments) => distinctSegments switch
    {
        <= 1 => 1f,
        2 => .8f,
        3 => .65f,
        _ => .5f
    };

    internal const int VolleyPeriod = 100;
    internal static byte NextRound(byte round) => (byte)((round + 1) % 5);
    internal static bool SlagDue(byte nextRound, int tick) => tick == 46 && nextRound is 2 or 4;
    internal static bool WallEngaged(int owner, int mouth, float despawn, bool validTarget, bool horrified, float distanceSquared) =>
        owner == mouth && despawn == 0 && validTarget && horrified && distanceSquared <= 3000f * 3000f;

    internal static float WallFront(float center, int width, int direction, int index) =>
        center + direction * (width * .5f + 12 + index * 38);

    // Even steep volleys must outrun subsequent vanilla speed increases in Legendary.
    internal static float WallShotSpeed(float aim, float wallSpeed, int direction) =>
        direction * Math.Max(10f, Math.Abs(wallSpeed) + Math.Max(3f, aim * direction));
    internal static bool Live(int age, int warning, int duration) =>
        age > warning && age <= warning + duration;
    internal static int DisplayAge(int synced, int elapsed, int warning, int duration) =>
        Math.Min(synced + elapsed, synced <= warning ? warning : warning + duration + 1);

    // Master damage before the hit-time ShotDamage multiplier and player defense.
    internal const int Gel = 66, Fang = 78, Spit = 90, Phantom = 168;
    internal const int Bubble = 138, Sting = 102, Bone = 114;
    internal const int Volley = 120, Sweep = 216, Slag = 132;
    internal const int Laser = 174, Probe = 204, Sniper = 270, Flame = 180, Saw = 186;
    internal const int Petal = 198, Thorn = 234, Spore = 210;
    internal const int Column = 348, Quake = 234, TempleBeam = 336;
    internal const int Frost = 222, Fireball = 234, Arc = 276, Star = 354;
    internal static int RawDamage(int master) => master / 6;
}

internal sealed class PierceHistory
{
    private ulong start;
    private readonly HashSet<object> segments = new(ReferenceEqualityComparer.Instance);

    internal float Record(object segment, ulong now, bool destroyer = false)
    {
        if (segments.Count == 0 || now - start >= BossRules.PierceWindow)
        {
            start = now;
            segments.Clear();
        }
        segments.Add(segment);
        return destroyer ? BossRules.DestroyerScale(segments.Count) : BossRules.PierceScale(segments.Count);
    }
}
