namespace FracturedRefrain.Common.Hardmode.Outings;

internal static class OutingStamps
{
    // Bits 0..2 are lighthouse wins. Bits 3..5 used to be independent stops.
    internal static byte Restore(int saved) => (byte)((saved | saved << 3) & 0x3f);
    internal static byte Pair(int tier) => tier is >= 0 and < 3 ? Restore(1 << tier) : (byte)0;
}
