using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.FerAirdrop;

public sealed class FerTransaction : ModPlayer
{
    private readonly record struct Order(int Id, byte Npc, byte Tier)
    {
        internal bool Valid => Id > 0 && Npc < Main.maxNPCs && Tier <= 2;

        internal ModPacket Packet(PacketType type)
        {
            ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
            packet.Write((byte)type);
            packet.Write(Id);
            packet.Write(Npc);
            packet.Write(Tier);
            return packet;
        }
    }

    private static int nextId;
    private Order? pending;
    private uint sentAt;
    private object connection;
    private int lastId;
    private uint? attemptedAt;

    internal static bool Busy => Main.netMode != NetmodeID.Server &&
        Main.LocalPlayer.GetModPlayer<FerTransaction>().pending.HasValue;

    public override void Load()
    {
        PacketHandler.Register(PacketType.FerAirdropRequest,
            static (reader, sender, size) => Handle(reader, sender, PacketType.FerAirdropRequest, size));
        PacketHandler.Register(PacketType.FerAirdropResult,
            static (reader, sender, size) => Handle(reader, sender, PacketType.FerAirdropResult, size));
    }

    public override void OnEnterWorld() => pending = null;

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer ||
            pending is not Order order || unchecked(Main.GameUpdateCount - sentAt) < 600)
            return;
        pending = null;
        if (!Main.ServerSideCharacter && !Netplay.Disconnect)
            ResyncInventory();
        Show(order, FerResult.Timeout, []);
    }

    internal static void Request(int npcIndex, byte tier)
    {
        if (Main.netMode == NetmodeID.Server || Busy || (uint)npcIndex >= Main.maxNPCs || tier > 2 || nextId == int.MaxValue)
            return;
        var transaction = Main.LocalPlayer.GetModPlayer<FerTransaction>();
        var order = new Order(++nextId, (byte)npcIndex, tier);
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            transaction.Settle(order);
            return;
        }
        if (Netplay.Disconnect || Netplay.Connection is not { IsActive: true, State: 10 } ||
            Main.LocalPlayer.HasLockedInventory())
        {
            transaction.Show(order, FerResult.Busy, []);
            return;
        }
        transaction.pending = order;
        transaction.sentAt = Main.GameUpdateCount;
        order.Packet(PacketType.FerAirdropRequest).Send();
    }

    private bool CanTrade(byte index)
    {
        NPC npc = Main.npc[index];
        return ShatteredFirmamentSystem.InMainWorld && Player.active && !Player.dead && !Player.ghost &&
            !Player.CCed && !Player.noItems && Player.talkNPC == index && npc.active && npc.life > 0 &&
            !npc.IsShimmerVariant && npc.ModNPC is Fer { IsRetreating: false } && Player.WithinRange(npc.Center, 160f);
    }

    private void Settle(Order order)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (Main.netMode == NetmodeID.Server)
        {
            object socket = Netplay.Clients[Player.whoAmI].Socket;
            if (connection != socket)
            {
                connection = socket;
                lastId = 0;
                attemptedAt = null;
            }
            if (order.Id <= lastId)
                return;
            lastId = order.Id;
            if (attemptedAt is uint last && unchecked(Main.GameUpdateCount - last) < 30)
            {
                Reply(order, FerResult.Busy, []);
                return;
            }
            attemptedAt = Main.GameUpdateCount;
        }
        if (!CanTrade(order.Npc))
        {
            Reply(order, FerResult.Invalid, []);
            return;
        }
        if (Player.HasLockedInventory())
        {
            Reply(order, FerResult.Busy, []);
            return;
        }
        FerResult result = FerPayment.Prepare(Player.inventory, order.Tier, out Item[] plan);
        if (result != FerResult.Success)
        {
            Reply(order, result, []);
            return;
        }
        var rewards = FerLoot.Roll(order.Tier);
        Commit(plan, rewards);
        Reply(order, FerResult.Success, rewards);
    }

    private void Commit(Item[] plan, (int Type, int Stack, bool Rare, bool Fish)[] rewards)
    {
        FerPayment.Fill(plan, rewards);
        ulong changed = 0;
        for (int slot = 0; slot < FerPayment.Slots; ++slot)
        {
            if (!ReferenceEquals(plan[slot], Player.inventory[slot]))
                changed |= 1UL << slot;
        }
        Array.Copy(plan, Player.inventory, FerPayment.Slots);
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.netMode == NetmodeID.Server && Main.ServerSideCharacter)
            for (int slot = 0; slot < FerPayment.Slots; ++slot)
                if ((changed & (1UL << slot)) != 0)
                    Sync(slot);
        if (Main.netMode != NetmodeID.Server)
            Recipe.FindRecipes(canDelayCheck: true);
    }

    private void Sync(int slot) => NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: slot);

    private void ResyncInventory()
    {
        for (int slot = 0; slot < FerPayment.Slots; ++slot)
            Sync(slot);
    }

    private void Reply(Order order, FerResult result, (int Type, int Stack, bool Rare, bool Fish)[] rewards)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Show(order, result, rewards);
            return;
        }
        ModPacket reply = order.Packet(PacketType.FerAirdropResult);
        reply.Write((byte)Player.whoAmI);
        reply.Write((byte)result);
        foreach (var prize in rewards)
        {
            reply.Write((ushort)prize.Type);
            reply.Write((ushort)prize.Stack);
            reply.Write((byte)((prize.Rare ? 1 : 0) | (prize.Fish ? 2 : 0)));
        }
        reply.Send(result == FerResult.Success ? -1 : Player.whoAmI);
    }

    private static void Handle(BinaryReader reader, int sender, PacketType type, int size)
    {
        bool request = type == PacketType.FerAirdropRequest;
        if (request)
        {
            if (Main.netMode != NetmodeID.Server || size != 7 || (uint)sender >= Main.maxPlayers ||
                Netplay.Clients[sender] is not { State: 10, PendingTermination: false, Socket: not null })
                return;
        }
        else if (type != PacketType.FerAirdropResult || Main.netMode != NetmodeID.MultiplayerClient ||
            size is not (9 or 14 or 109))
            return;
        var order = new Order(reader.ReadInt32(), reader.ReadByte(), reader.ReadByte());
        if (!order.Valid)
            return;
        if (request)
        {
            Main.player[sender].GetModPlayer<FerTransaction>().Settle(order);
            return;
        }

        int owner = reader.ReadByte();
        FerResult result = (FerResult)reader.ReadByte();
        int count = result != FerResult.Success ? 0 : order.Tier == 2 ? 20 : 1;
        if (owner >= Main.maxPlayers || result > FerResult.Busy || size != 9 + 5 * count ||
            owner != Main.myPlayer && (count == 0 || !Main.player[owner].active))
            return;

        var rewards = new (int Type, int Stack, bool Rare, bool Fish)[count];
        for (int i = 0; i < count; ++i)
        {
            int item = reader.ReadUInt16(), stack = reader.ReadUInt16(), flags = reader.ReadByte();
            if (item <= 0 || !ContentSamples.ItemsByType.TryGetValue(item, out Item sample) ||
                stack == 0 || stack > sample.maxStack || flags is not (0 or 1 or 3))
                return;
            rewards[i] = (item, stack, flags != 0, flags == 3);
        }
        var transaction = Main.player[owner].GetModPlayer<FerTransaction>();
        if (owner == Main.myPlayer)
        {
            if (transaction.pending != order)
                return;
            transaction.pending = null;
            // MessageBuffer case 5 ignores our own inventory on ordinary tML characters.
            // Mirror the approved batch on the current wallet. Never restore a stale snapshot.
            if (count > 0 && !Main.ServerSideCharacter)
            {
                result = FerPayment.Prepare(transaction.Player.inventory, order.Tier, out Item[] plan);
                if (transaction.Player.HasLockedInventory() || transaction.Player.dead)
                    result = FerResult.Invalid;
                if (result == FerResult.Success)
                    transaction.Commit(plan, rewards);
                else
                {
                    transaction.ResyncInventory();
                    rewards = [];
                }
            }
        }
        transaction.Show(order, result, rewards);
    }

    private void Show(Order order, FerResult result, (int Type, int Stack, bool Rare, bool Fish)[] rewards)
    {
        var prize = Array.Find(rewards, p => p.Fish);
        if (prize.Type == 0)
            prize = Array.Find(rewards, p => p.Rare);
        if (prize.Type == 0 && rewards.Length > 0)
            prize = rewards[0];
        FerAirdropVisual.Receive(Player.whoAmI, order.Npc, order.Tier, result, prize.Type, prize.Stack, prize.Rare, prize.Fish);
    }
}
