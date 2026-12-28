using System;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.FerAirdrop;

internal enum FerResult : byte { Success, Insufficient, NoRoom, Invalid, Busy, Timeout }

// Only change a private copy until both change and the entire delivery fit.
// Banks, ammo and the mouse slot are deliberately excluded from this wallet.
internal static class FerPayment
{
    internal const int Slots = 54;
    private const int Pack = 50;
    private static readonly int[] Value = [1, 100, 10000, 1000000];

    internal static FerResult Prepare(Item[] inventory, byte tier, out Item[] plan)
    {
        plan = inventory[..Slots];
        int due = tier switch { 0 => 5000, 1 => 50000, 2 => 1000000, _ => 0 };
        if (due == 0)
            return FerResult.Invalid;

        // Use exact denominations first, then break at most one larger coin.
        for (int c = 3; c >= 0; --c)
            for (int s = Slots - 1; s >= 0 && due >= Value[c]; --s)
            {
                Item coin = plan[s];
                if (coin.type != ItemID.CopperCoin + c || coin.IsAir || coin.stack > coin.maxStack)
                    continue;
                int count = Math.Min(coin.stack, due / Value[c]);
                Adjust(plan, s, -count);
                due -= count * Value[c];
            }
        if (due > 0)
        {
            for (int c = 1; c <= 3 && due > 0; ++c)
                for (int s = Slots - 1; s >= 0 && due > 0; --s)
                {
                    Item coin = plan[s];
                    if (coin.type == ItemID.CopperCoin + c && !coin.IsAir && coin.stack <= coin.maxStack && Value[c] > due)
                    {
                        Adjust(plan, s, -1);
                        due -= Value[c];
                    }
                }
            if (due > 0)
                return FerResult.Insufficient;
            for (int c = 2; c >= 0; --c)
            {
                int change = -due / Value[c];
                due += change * Value[c];
                for (int s = Slots - 1; s >= 0 && change > 0; --s)
                {
                    Item coin = plan[s];
                    if (coin.type != ItemID.CopperCoin + c || coin.IsAir || coin.stack >= coin.maxStack)
                        continue;
                    int add = Math.Min(coin.maxStack - coin.stack, change);
                    Adjust(plan, s, add);
                    change -= add;
                }
                if (change > 0)
                {
                    int slot = Array.FindLastIndex(plan, item => item.IsAir);
                    if (slot < 0)
                        return FerResult.NoRoom;
                    plan[slot] = new Item(ItemID.CopperCoin + c, change);
                }
            }
        }

        // Reserve for the worst roll up front, so free space cannot filter the prize pool.
        int required = tier == 2 ? 20 : 1;
        for (int s = 0; s < Pack; ++s)
            if (plan[s].IsAir && --required == 0)
                return FerResult.Success;
        return FerResult.NoRoom;
    }

    private static void Adjust(Item[] plan, int slot, int count)
    {
        Item coin = plan[slot].Clone();
        coin.stack += count;
        plan[slot] = coin.stack == 0 ? new Item() : coin;
    }

    internal static void Fill(Item[] plan, (int Type, int Stack, bool Rare, bool Fish)[] rewards)
    {
        // Only merge newly generated stacks, never overwrite existing modded item data.
        Span<int> fresh = stackalloc int[rewards.Length];
        int cursor = 0, used = 0;
        foreach (var prize in rewards)
        {
            int count = prize.Stack;
            for (int i = 0; i < used && count > 0; i++)
            {
                Item stack = plan[fresh[i]];
                if (stack.type != prize.Type || stack.stack >= stack.maxStack)
                    continue;
                int add = Math.Min(count, stack.maxStack - stack.stack);
                stack.stack += add;
                count -= add;
            }
            if (count > 0)
            {
                while (!plan[cursor].IsAir)
                    ++cursor;
                fresh[used++] = cursor;
                plan[cursor++] = new Item(prize.Type, count);
            }
        }
    }
}
