using System;

namespace FracturedRefrain.Common;

internal static class LibraryBalance
{
    internal static int Outline(int players, bool expert, bool master) =>
        (master ? 4000 : expert ? 3400 : 2800) * (10 + 6 * Math.Max(0, players - 1)) / 10;

    internal static int Life(int value, bool upgraded) => upgraded ? value * 2 : value;
    internal static int Damage(int value, bool upgraded) => upgraded ? (value * 5 + 2) / 4 : value;

    internal static bool Connected(int state, bool pendingTermination) => state == 10 && !pendingTermination;

    internal static bool BlocksSummon(bool boss, int activeType, int notebookType) => boss || activeType == notebookType;

    internal static bool AllowedTarget(bool temporary, bool inside) => temporary || inside;

    internal static bool CanUseShelf(bool hasLibrary, bool golemDown, bool activeBookcase, float distanceSquared) =>
        !hasLibrary && golemDown && activeBookcase && distanceSquared <= 80 * 80;

    internal static bool SafeShelf(int x, int y, int width, int height) =>
        x >= 92 && x <= width - 92 && y >= 57 && y <= height - 57;
}
