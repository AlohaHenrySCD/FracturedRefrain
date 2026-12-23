using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

// PacketHandler accepts fixed sizes only. A series of 19-byte rows is sealed by
// a 7-byte count. Keep the approved rows locked until the matching commit or abort.
internal static partial class Shipyard
{
    private static int incoming, approved, completed, approvalTicks;
    private static readonly List<Change> Rows = [];
    private static readonly List<Change> Locked = [];
    internal static bool Busy => approved != 0;

    internal static void Reset()
    {
        Pending = awaiting = null;
        incoming = approved = completed = approvalTicks = 0;
        Rows.Clear();
        Locked.Clear();
    }

    private static void SyncSlots(Player player, IEnumerable<Change> changes)
    {
        foreach (Change change in changes)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, change.Slot);
    }

    private static ModPacket Header(HarborAction action, int id)
    {
        var packet = HarborPackets.Create(PacketType.HarborRequest);
        packet.Write((byte)action);
        packet.Write(id);
        return packet;
    }

    private static void Signal(HarborAction action, int id, int recipient = -1) =>
        Header(action, id).Send(recipient);

    private static void SendOrder(Order order, bool commit)
    {
        foreach (Change change in order.Changes)
        {
            ModPacket row = Header(commit ? HarborAction.Result : HarborAction.Quote, order.Id);
            row.Write(change.Slot);
            row.Write(change.Type);
            row.Write(change.Before);
            row.Write(change.After);
            row.Send(order.Owner.whoAmI);
        }
        ModPacket end = Header(commit ? HarborAction.Commit : HarborAction.Confirm, order.Id);
        end.Write((byte)order.Changes.Count);
        end.Send(order.Owner.whoAmI);
    }

    internal static void Reply(BinaryReader reader, Player player)
    {
        HarborAction action = (HarborAction)reader.ReadByte();
        int id = reader.ReadInt32();
        if (Main.netMode != NetmodeID.Server || Main.ServerSideCharacter)
            return;
        if (action is HarborAction.Applied or HarborAction.ApplyFailed)
        {
            if (awaiting is Order order && order.Owner == player && order.Id == id)
            {
                awaiting = null;
                Complete(order, action == HarborAction.Applied);
            }
            return;
        }
        if (action is HarborAction.Ready or HarborAction.Abort)
            Finish(player, id, action == HarborAction.Ready && Netplay.Clients[player.whoAmI].State == 10);
    }

    internal static void Receive(BinaryReader reader, int size)
    {
        HarborAction action = (HarborAction)reader.ReadByte();
        int id = reader.ReadInt32();
        if (id <= completed || Main.ServerSideCharacter || Main.netMode != NetmodeID.MultiplayerClient)
            return;
        if (size == 6 && action == HarborAction.Abort && (id == approved || id == incoming))
        {
            Release(id);
            return;
        }
        bool rowPacket = size == 19 && action is HarborAction.Result or HarborAction.Quote;
        if (!rowPacket && (size != 7 || action is not (HarborAction.Commit or HarborAction.Confirm)))
            return;
        bool commit = action is HarborAction.Result or HarborAction.Commit;
        if (commit ? id != approved : Busy)
            return;
        if (incoming != id)
        {
            Rows.Clear();
            incoming = id;
        }
        if (rowPacket)
        {
            Change row = new(reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            if (row.Slot < 50 && row.Type > 0 && row.Type < ItemLoader.ItemCount &&
                (row.Before == 0 && row.After == 1 || row.After >= 0 && row.After < row.Before) &&
                !Rows.Any(c => c.Slot == row.Slot))
                Rows.Add(row);
            return;
        }
        Player player = Main.LocalPlayer;
        bool complete = reader.ReadByte() == Rows.Count && Rows.Count > 0;
        if (!commit)
        {
            if (complete && Rows.All(row => row.Matches(player)) && HarborInterface.InYard &&
                Available(player) && !Main.playerInventory &&
                Main.mouseItem.IsAir && player.itemAnimation == 0)
            {
                Locked.AddRange(Rows);
                Rows.Clear();
                approved = id;
                approvalTicks = ApprovalTimeout;
                Signal(HarborAction.Ready, id);
            }
            else
            {
                Release(id);
                Signal(HarborAction.Abort, id);
            }
            return;
        }
        bool applied = complete && Locked.SequenceEqual(Rows) && ApplyLocal(player);
        Acknowledge(player, id, applied);
    }

    private static bool ApplyLocal(Player player)
    {
        if (!Rows.All(row => row.Matches(player)))
        {
            Rows.Clear();
            if (Locked.Count == 1 && Locked[0].Before == 0)
            {
                int type = Locked[0].Type;
                if (!ReturnSlot(player, type, Rows))
                {
                    Item previous = Main.item[Main.maxItems];
                    int index = player.QuickSpawnItem(player.GetSource_Misc("ShipyardReturn"), type);
                    return ((uint)index < Main.maxItems || index == Main.maxItems && Main.item[index] != previous) &&
                        Main.item[index] is { active: true, stack: 1 } drop && drop.type == type;
                }
            }
            else
            {
                foreach (var group in Locked.GroupBy(row => row.Type))
                    if (!Take(player, group.Key, group.Sum(row => row.Before - row.After), Rows))
                        return false;
            }
        }
        foreach (Change row in Rows)
            row.Apply(player);
        return true;
    }

    private static void Acknowledge(Player player, int id, bool applied)
    {
        // Reconcile the server's original slots too, including a failed debit or a moved return.
        SyncSlots(player, applied ? Locked.UnionBy(Rows, row => row.Slot) : Locked);
        Release(id);
        Signal(applied ? HarborAction.Applied : HarborAction.ApplyFailed, id);
    }

    private static void UpdateApproval()
    {
        if (Busy && --approvalTicks <= 0)
            Acknowledge(Main.LocalPlayer, approved, false);
    }

    private static void Release(int id)
    {
        completed = id;
        incoming = approved = approvalTicks = 0;
        Rows.Clear();
        Locked.Clear();
    }
}

// Prevent an automatic pickup from occupying a reserved return slot.
internal sealed class ShipyardPickup : GlobalItem
{
    public override bool CanPickup(Item item, Player player) =>
        Main.netMode != NetmodeID.MultiplayerClient || player.whoAmI != Main.myPlayer || !Shipyard.Busy;
}
