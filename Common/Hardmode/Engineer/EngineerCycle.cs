using System;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// A single NPC.ai slot holds the whole attack schedule. Negative values retain
// the opening phase, so crossing a threshold never shortens an earned vent.
internal readonly record struct EngineerCycle(int Phase, int Round, int Tick, bool CrossOnOdd = false)
{
    internal int Length => Phase switch { 1 => 240, 2 => 210, _ => 180 };
    internal int Overload => Phase switch { 1 => 330, 2 => 300, _ => 240 };
    internal bool CrossRound => Phase == 3 && Tick >= 0 && (Round % 2 != 0) == CrossOnOdd;
    internal bool Cross => CrossRound && Tick == 1;
    internal bool Rail => !CrossRound && Tick == 1;
    internal bool Vertical => Phase >= 2 && Round % 2 != 0;
    internal int HammerStart => CrossRound ? 61 : Phase == 1 ? 81 : 31;
    internal bool Hammer => Tick == HammerStart;
    internal bool Volley => !CrossRound && (Phase switch
    {
        1 => Tick == 155,
        2 => Tick is 1 or 125,
        _ => Tick is 1 or 96
    });
    internal bool Drone => Round == 0 && Tick == 150;

    // 3 phases, 4 rounds, up to 240 ticks per round. All values are exact floats.
    internal int Packed => Tick < 0
        ? Tick - (Phase - 1) * 1000
        : (Phase - 1) * 1000 + Round * 250 + Tick + (CrossOnOdd ? 3000 : 0);

    internal static EngineerCycle Decode(int packed)
    {
        if (packed < 0) return new(1 - packed / 1000, 0, packed % 1000);
        return new(1 + packed / 1000 % 3, packed % 1000 / 250, packed % 250, packed >= 3000);
    }

    internal EngineerCycle Next(int life, int lifeMax, int broken)
    {
        int requested = life * 100L <= lifeMax * 35L ? 3 : life * 100L <= lifeMax * 70L ? 2 : 1;
        int phase = Math.Max(Phase, requested);
        if (Tick < 0)
            return Tick == -1 ? new(phase, 0, 0) : this with { Tick = Tick + 1 };

        int completed = Round + (Tick >= Length ? 1 : 0);
        int limit = 4 - (broken & 1) - ((broken >> 1) & 1);
        if (completed >= limit) return new(Phase, 0, -Overload);

        // Rewind just the incomplete round. The first meltdown attack must be
        // a cross even when an odd number of rounds have already been earned.
        if (phase != Phase) return new(phase, completed, 1, phase == 3 && completed % 2 != 0);
        return new(phase, completed, Tick >= Length ? 1 : Tick + 1, CrossOnOdd);
    }
}
