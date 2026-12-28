using System;
using System.Collections.Generic;

namespace FracturedRefrain.Common.Hardmode.Foundry;

internal static class WorkshopRules
{
    internal const int ThreatRadius = 12 * 16;
    internal static bool InStation(int dx, int dy) => dx is >= -1 and <= 1 && dy is >= -1 and <= 1;

    // Rows select upper, middle and lower. The current floor doubles as a shortcut.
    internal static int Destination(int floor, int row) => row != floor ? row : floor == 1 ? 0 : 1;

    internal static bool Recruiting(bool restored, bool hiring) => !restored || hiring;

    internal static bool ConfirmMove(bool sameOwner, bool samePosition, ulong now, ulong until) =>
        sameOwner && samePosition && now < until;

    internal static bool MatchesRefit(byte target, int slot, int token, int index, byte current) =>
        token is >= 16 and <= short.MaxValue && slot is >= 0 and <= 9 &&
        FoundryRules.CanRefit(current, target) && current == (token & 3) && index == ((token >> 2) & 3);

    internal static string Key(string name, int reward) => reward + "/" + name.Trim();

    internal static int Missing(HashSet<string> records, string name, int mask)
    {
        for (int i = 0; i < 3; i++)
            if (records.Contains(Key(name, i))) mask &= ~(1 << i);
        return mask;
    }

    // A retry may arrive before the first acknowledgment or after a reconnect.
    // Record each successful insertion with the character, never a failed attempt.
    internal static bool Deliver(HashSet<string> records, string owner, int reward, Func<bool> insert)
    {
        string key = Key(owner, reward);
        if (records.Contains(key) || !insert()) return false;
        return records.Add(key);
    }

    internal static bool Accept(ref int offered, int reward, bool confirmed)
    {
        if (reward is < 0 or > 2 || !confirmed || (offered & (1 << reward)) == 0) return false;
        offered &= ~(1 << reward);
        return true;
    }
}
