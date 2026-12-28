using System;

namespace FracturedRefrain.Common.Hardmode;

[Flags]
internal enum Record : ushort
{
    None = 0, Captain = 1, Engineer = 2, Notebook = 4,
    West = 8, East = 16, Seam = 32, Archive = 64, Message = 128, Reader = 256,
    Patch = 512, Patrol = 1024, Order = 2048, Doll = 4096, Needle = 8192,
    Watch = 16384, Ticket = 32768
}

internal static class ExpeditionRules
{
    internal static bool Connected(int state, bool pendingTermination) => state == 10 && !pendingTermination;

    internal static bool ShowCard(bool seen, bool activeRequest, bool carriesCard) =>
        carriesCard && (!seen || activeRequest);
}
