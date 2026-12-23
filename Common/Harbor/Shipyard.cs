using System;
using System.Collections.Generic;
using System.Linq;
using FracturedRefrain.Content.Items.Harbor;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

internal static partial class Shipyard
{
    internal const int Room = 8;
    private const int QuoteTimeout = 600;
    private const int ApprovalTimeout = QuoteTimeout + 60;
    private const int ReceiptTimeout = ApprovalTimeout + 60;

    internal static (int Type, int Count)[] Materials =>
    [
        (ModContent.ItemType<TideCedarKeel>(), 24),
        (ModContent.ItemType<LighthouseBrassBand>(), 10),
        (ModContent.ItemType<StarTideCanvas>(), 8)
    ];

    internal readonly record struct Change(byte Slot, int Type, int Before, int After)
    {
        internal bool Matches(Player player)
        {
            Item item = player.inventory[Slot];
            return Before == 0 ? item.IsAir : item.type == Type && item.stack == Before;
        }

        internal void Apply(Player player)
        {
            if (Before == 0)
                player.inventory[Slot] = new Item(Type);
            else if (After == 0)
                player.inventory[Slot].TurnToAir();
            else
                player.inventory[Slot].stack = After;
        }
    }

    internal sealed record Order(int Id, Player Owner, HarborAction Action, byte Argument,
        List<Change> Changes, ShipMod Part = null);

    internal static bool Available(Player player) => HarborMap.Active && player.active && !player.dead &&
        !player.ghost && !player.CCed && player.GetModPlayer<HarborPlayer>() is
            { Room: Room, Region: 0, Sailing: false, InAnyArcade: false } &&
        HarborResident.OnDuty(Room) && HarborSystem.Near(player, HarborCity.Resident(Room), 10);

    internal static bool Empty => !HarborShip.Occupied && HarborShip.Docked && HarborShip.Region == 0;
    internal static int Count(Player player, int type)
    {
        int total = 0;
        for (int i = 0; i < 50; i++)
            if (player.inventory[i].type == type)
                total += player.inventory[i].stack;
        return total;
    }

    // Collect the complete debit before changing any slot, including on a client re-scan.
    private static bool Take(Player player, int type, int count, List<Change> changes)
    {
        for (byte i = 0; i < 50 && count > 0; i++)
        {
            Item item = player.inventory[i];
            if (item.type != type || item.IsAir)
                continue;
            int take = Math.Min(item.stack, count);
            changes.Add(new(i, type, item.stack, item.stack - take));
            count -= take;
        }
        return count == 0;
    }

    private static bool ReturnSlot(Player player, int type, List<Change> changes)
    {
        for (byte i = 0; i < 50; i++)
            if (player.inventory[i].IsAir)
            {
                changes.Add(new(i, type, 0, 1));
                return true;
            }
        return false;
    }

    private static int serial;
    private static Order Plan(int id, Player player, HarborAction action, byte argument)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Available(player) || !Empty ||
            !HarborCity.Intact(Room))
            return null;

        List<Change> changes = [];
        if (action == HarborAction.Build && argument == Room && !HarborSystem.Built)
        {
            foreach (var (type, count) in Materials)
                if (!Take(player, type, count, changes))
                    return null;
            return new(id, player, action, argument, changes);
        }

        if (!HarborSystem.Built)
            return null;
        if (action == HarborAction.Install && argument < 50 * ShipModRegistry.Slots.Length)
        {
            ShipSlot slot = (ShipSlot)(argument / 50);
            byte index = (byte)(argument % 50);
            Item item = player.inventory[index];
            ShipMod part = ShipModRegistry.Match(slot, item.type);
            if (part == null || item.IsAir || ShipModRegistry.Key(slot).Length != 0)
                return null;
            changes.Add(new(index, item.type, item.stack, item.stack - 1));
            return new(id, player, action, argument, changes, part);
        }
        if (action == HarborAction.Remove && argument < ShipModRegistry.Slots.Length &&
            ShipModRegistry.Active((ShipSlot)argument) is ShipMod installed &&
            ReturnSlot(player, installed.ItemType, changes))
            return new(id, player, action, argument, changes, installed);
        return null;
    }

    internal static Order Pending { get; private set; }
    private static Order awaiting;
    internal static bool AwaitingApplication => awaiting != null;
    private static int remaining;

    internal static Order Reserve(Player player, HarborAction action, byte argument)
    {
        if (Pending != null || AwaitingApplication)
            return null;
        remaining = QuoteTimeout;
        return Pending = Plan(++serial, player, action, argument);
    }

    internal static bool Commit(Player player, int id)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Pending is not Order order ||
            player != order.Owner || order.Id != id)
            return false;
        Pending = null;
        Order check = Plan(id, player, order.Action, order.Argument);
        if (check == null || check.Part != order.Part || !check.Changes.SequenceEqual(order.Changes))
            return false;

        foreach (Change change in order.Changes)
            change.Apply(player);
        if (order.Action == HarborAction.Build)
            HarborSystem.Build();
        else
            ShipModRegistry.Set(order.Part.Slot, order.Action == HarborAction.Install ? order.Part.Key : "");
        return true;
    }

    internal static void Start(Player player, HarborAction action, byte argument)
    {
        Order order = Reserve(player, action, argument);
        if (order == null)
        {
            HarborSystem.Tell(player, "OrderRejected");
            return;
        }
        if (Main.netMode == NetmodeID.Server && !Main.ServerSideCharacter)
            SendOrder(order, false);
        else
            Finish(player, order.Id, true);
    }

    private static void Finish(Player player, int id, bool ready)
    {
        if (Pending is not Order order || order.Owner != player || id != order.Id)
            return;
        bool ordinary = Main.netMode == NetmodeID.Server && !Main.ServerSideCharacter;
        if (!ready || !Commit(player, id))
        {
            Pending = null;
            if (ordinary)
                Signal(HarborAction.Abort, id, player.whoAmI);
            HarborSystem.Tell(player, "OrderRejected");
            return;
        }
        if (ordinary)
        {
            // Keep later orders and ship services from depending on an unconfirmed change.
            awaiting = order;
            remaining = ReceiptTimeout;
            SendOrder(order, true);
            return;
        }
        if (Main.netMode == NetmodeID.Server)
            SyncSlots(player, order.Changes);
        Complete(order, true);
    }

    private static void Complete(Order order, bool applied)
    {
        if (!applied)
        {
            if (order.Action == HarborAction.Build)
                HarborSystem.CancelBuild();
            else
                ShipModRegistry.Set(order.Part.Slot, order.Action == HarborAction.Install ? "" : order.Part.Key);
        }
        HarborSystem.Changed();
        HarborSystem.Tell(order.Owner, !applied ? "OrderCancelled" : order.Action == HarborAction.Build ? "Built" : "Refitted");
    }

    internal static void Disconnect(Player player)
    {
        if (awaiting?.Owner == player)
        {
            awaiting = null;
            HarborSystem.Changed();
        }
        if (Pending?.Owner == player)
            Pending = null;
        if (Main.netMode == NetmodeID.MultiplayerClient && Main.myPlayer == player.whoAmI)
            Reset();
    }

    internal static void Update()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            UpdateApproval();
            return;
        }
        if (awaiting is Order sent)
        {
            // A missing receipt is ambiguous. Never refund a possibly delivered item.
            if (!sent.Owner.active || Netplay.Clients[sent.Owner.whoAmI].State != 10 || --remaining <= 0)
            {
                awaiting = null;
                HarborSystem.Changed();
            }
            return;
        }
        if (Pending is not Order order)
            return;
        Player player = order.Owner;
        if (!player.active || Main.netMode == NetmodeID.Server && Netplay.Clients[player.whoAmI].State != 10)
            Pending = null;
        else if (--remaining <= 0 || !Available(player) || !HarborCity.Intact(Room))
            Finish(player, order.Id, false);
    }
}
