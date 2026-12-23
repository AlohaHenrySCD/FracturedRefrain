using System.Numerics;

namespace FracturedRefrain.Common.Systems;

// IDs are persisted as bit (id - 1). Keep each group in Past / Fer / Anomaly order.
public enum InvestigationClue
{
    OldBookLoan = 1,
    FerShimmer = 2,
    MidnightTrain = 3,
    ClockworkRabbitWatch = 4,
    DungeonBell = 5,
    AzureLoongFate = 6,
    ReservedPast3 = 7,
    ReservedFer3 = 8,
    ReservedAnomaly3 = 9,
    ReservedPast4 = 10,
    ReservedFer4 = 11,
    ReservedAnomaly4 = 12,
    ReservedPast5 = 13,
    ReservedFer5 = 14,
    ReservedAnomaly5 = 15,
    ReservedPast6 = 16,
    ReservedFer6 = 17,
    ReservedAnomaly6 = 18
}

internal enum InvestigationHint
{
    None, Early, Advanced, MissingPast, MissingFer, MissingAnomaly, Ready
}

internal struct InvestigationProgress
{
    private const int PastMask = 0b001_001_001_001_001_001;
    private const int FerMask = PastMask << 1;
    private const int AnomalyMask = PastMask << 2;
    private const int AllMask = PastMask | FerMask | AnomalyMask;

    public int Mask { get; private set; }

    public InvestigationProgress(int mask) => Mask = (mask & ~AllMask) == 0 ? mask : 0;

    private static int Bit(InvestigationClue clue) =>
        (int)clue is >= 1 and <= 18 ? 1 << ((int)clue - 1) : 0;

    public bool HasClue(InvestigationClue clue) => (Mask & Bit(clue)) != 0;

    public bool TryRecord(InvestigationClue clue)
    {
        int bit = Bit(clue);
        if (bit == 0 || (Mask & bit) != 0)
            return false;
        Mask |= bit;
        return true;
    }

    private int Count(int mask) => BitOperations.PopCount((uint)(Mask & mask));
    private int Total => Count(AllMask);
    public bool CanEnterReality => Total >= 9 && Count(PastMask) >= 2 && Count(FerMask) >= 2 && Count(AnomalyMask) >= 2;
    public bool CanReachTrueEnding => CanEnterReality && Total >= 14;

    // The Guide only knows about the entrance. Never branch on the ending here.
    public InvestigationHint GuideHint => Total switch
    {
        < 3 => InvestigationHint.None,
        < 6 => InvestigationHint.Early,
        < 9 => InvestigationHint.Advanced,
        _ when Count(PastMask) < 2 => InvestigationHint.MissingPast,
        _ when Count(FerMask) < 2 => InvestigationHint.MissingFer,
        _ when Count(AnomalyMask) < 2 => InvestigationHint.MissingAnomaly,
        _ => InvestigationHint.Ready
    };
}
