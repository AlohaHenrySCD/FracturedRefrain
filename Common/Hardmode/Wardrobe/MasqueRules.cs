using System;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

internal struct MasqueRules
{
    internal int Stacks { get; private set; }
    internal int Delay { get; private set; }
    private int hunt, mana, refundBudget, minionHits;

    internal void Reset()
    {
        // Changing outfits cannot bypass the last attack's cooldown.
        Stacks = hunt = mana = refundBudget = minionHits = 0;
    }

    internal void Tick()
    {
        if (Delay > 0) Delay--;
        if (hunt > 0 && --hunt == 0) Stacks = 0;
    }

    internal void Hunt()
    {
        hunt = 180;
        Stacks = Math.Min(5, Stacks + 1);
    }

    internal void Pay(int cost)
    {
        mana = Math.Min(240, mana + cost);
        refundBudget = Math.Min(24, refundBudget + cost);
    }

    internal bool Cast(bool critical, out int refund)
    {
        refund = 0;
        if ((!critical && mana < 80) || !Ready(30)) return false;
        if (mana >= 80) mana -= 80;
        refund = refundBudget / 4;
        refundBudget -= refund * 4;
        return true;
    }

    internal bool Volley(bool whip)
    {
        if (Delay > 0 || (!whip && ++minionHits < 8)) return false;
        minionHits = 0;
        return Ready(60);
    }

    internal bool Ready(int frames)
    {
        if (Delay > 0) return false;
        Delay = frames;
        return true;
    }

    // SyncProjectile sends the already resized top-left. Only local creation starts centered at 14x14.
    internal static (int Size, int Offset) StrikeBounds(bool claw, int currentSize, bool received)
    {
        int size = claw ? 46 : 152;
        return (size, received ? 0 : (currentSize - size) / 2);
    }

    // A later projectile slot may have already spent tick 50 before the first pre-update.
    internal static bool Haste(int time) => time is > 0 and < 50 && time % 25 is 1 or 9 or 17;
}
