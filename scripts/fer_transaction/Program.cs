// Offline tML. Real wallet, loot, packet dispatcher and owner mirror, with in-memory sockets.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.FerAirdrop;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.NPCs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Net.Sockets;

static void Check(bool pass, string message)
{
    if (!pass)
        throw new InvalidOperationException(message);
}

Terraria.Program.SavePath = AppContext.BaseDirectory;
Main.dedServ = Main.gameMenu = true;
Main.netMode = NetmodeID.Server;
Main.rand = new Terraria.Utilities.UnifiedRandom(247);
Lang.InitializeLegacyLocalization();
static Item[] Empty() => Enumerable.Range(0, 59).Select(_ => new Item()).ToArray();
static long Cash(Item[] items) => items.Take(54).Sum(i => i.type switch
{
    ItemID.PlatinumCoin => 1000000L * i.stack, ItemID.GoldCoin => 10000L * i.stack,
    ItemID.SilverCoin => 100L * i.stack, ItemID.CopperCoin => i.stack, _ => 0
});
static string Snapshot(Item[] items) => string.Join(",", items.Select(i => $"{i.type}:{i.stack}"));

var rng = new Random(371);
for (int n = 0; n < 3000; ++n)
{
    byte tier = (byte)(n % 3);
    var inventory = Empty();
    for (int i = 49; i <= 53; ++i)
        inventory[i] = new Item(rng.Next(ItemID.CopperCoin, ItemID.PlatinumCoin + 1), rng.Next(1, 99));
    inventory[58] = new Item(ItemID.PlatinumCoin);
    long before = Cash(inventory), price = tier == 2 ? 1000000 : tier == 1 ? 50000 : 5000;
    string initial = Snapshot(inventory);
    var status = FerPayment.Prepare(inventory, tier, out var plan);
    Check(status == (before >= price ? FerResult.Success : FerResult.Insufficient), "Payment eligibility");
    if (status == FerResult.Success)
        Check(Cash(plan) == before - price, "Exact change");
    Check(Snapshot(inventory) == initial, "Staging touched a live slot");
}
var full = Enumerable.Range(0, 59).Select(_ => new Item(ItemID.StoneBlock)).ToArray();
full[50] = new Item(ItemID.PlatinumCoin);
full[51] = new Item();
Check(FerPayment.Prepare(full, 0, out _) == FerResult.NoRoom && Cash(full) == 1000000, "No room for prize");
full[51] = new Item(ItemID.StoneBlock);
full[0] = new Item();
Check(FerPayment.Prepare(full, 0, out _) == FerResult.NoRoom && Cash(full) == 1000000, "Change consumes last slot");
for (int i = 0; i < 19; ++i)
    full[i] = new Item();
Check(FerPayment.Prepare(full, 2, out _) == FerResult.NoRoom, "Bundle requires 20 slots");
full[19] = new Item();
Check(FerPayment.Prepare(full, 2, out var bundle) == FerResult.Success, "Bundle exact fit");
FerPayment.Fill(bundle, Enumerable.Repeat((ItemID.StoneBlock + 0, 10, false, false), 20).ToArray());
Check(bundle[0].stack == 200 && bundle[20].stack == 1 && full[20].stack == 1, "Merge only fresh rewards");
Console.WriteLine("PASS 3000 randomized payments, capacity, atomicity, same-batch stacking");

const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
var mod = new FracturedRefrain.FracturedRefrain();
typeof(Mod).GetField("netID", Hidden | BindingFlags.Public).SetValue(mod, (short)0);
typeof(ModNet).GetField("netMods", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, new Mod[] { mod });
ContentInstance.Register(mod);
var module = new FerTransaction();
ContentInstance.Register(module);
module.Load();
for (int i = 0; i < 256; ++i)
{
    Netplay.Clients[i] = new RemoteClient { Id = i, State = 10, Socket = new Capture() };
    NetMessage.buffer[i] = new MessageBuffer { broadcast = i < 2 };
}
NetMessage.buffer[256] = new MessageBuffer();
Netplay.Connection = new RemoteServer { Socket = new Capture() };
var npc = (NPC)RuntimeHelpers.GetUninitializedObject(typeof(NPC));
Main.npc[7] = npc;
npc.active = true;
npc.life = 100;
typeof(NPC).GetProperty("ModNPC").SetValue(npc, new Fer());
static Player Make(int index)
{
    var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
    Main.player[index] = player;
    player.active = true;
    player.whoAmI = index;
    player.inventory = Empty();
    player.inventoryChestStack = new bool[59];
    player.disableVoidBag = -1;
    player.inventory[50] = new Item(ItemID.PlatinumCoin, 3);
    typeof(Player).GetProperty("talkNPC").SetValue(player, 7);
    var transaction = new FerTransaction();
    typeof(ModType<Player, ModPlayer>).GetProperty("Entity").SetValue(transaction, player);
    typeof(Player).GetField("modPlayers", Hidden).SetValue(player, new ModPlayer[] { transaction });
    return player;
}
var a = Make(0);
var b = Make(1);
static void Dispatch(int sender, byte[] frame)
{
    using var stream = new MemoryStream(frame) { Position = 4 };
    using var reader = new BinaryReader(stream);
    PacketHandler.Handle(reader, sender);
}
Check((byte)PacketType.FerAirdropRequest == 192 && (byte)PacketType.FerAirdropResult == 193, "Airdrop IDs");
byte[] request = [11, 0, 250, 0, 192, 1, 0, 0, 0, 7, 2];
mod.Unload();
Dispatch(0, request);
Check(Cash(a.inventory) == 3000000 && ((Capture)Netplay.Clients[0].Socket).Frame == null, "Unload clears handlers");
module.Load();
Dispatch(0, [.. request[..4], 149, .. request[5..]]);
Check(Cash(a.inventory) == 3000000 && ((Capture)Netplay.Clients[0].Socket).Frame == null, "Retired request ignored");
var c = Make(2);
static void Reject(byte[] frame, FerResult expected)
{
    var actor = Main.player[2];
    string before = Snapshot(actor.inventory);
    var socket = new Capture();
    Netplay.Clients[2].Socket = socket;
    Dispatch(2, frame);
    Check(socket.Frame is { Length: 13 } && socket.Frame[12] == (byte)expected &&
        Snapshot(actor.inventory) == before, $"Expected no change on {expected}");
}
c.dead = true;
Reject(request, FerResult.Invalid);
c.dead = false;
c.position.X = 180;
Reject(request, FerResult.Invalid);
c.position.X = 0;
c.inventoryChestStack[50] = true;
Reject(request, FerResult.Busy);
c.inventoryChestStack[50] = false;
c.inventory[50] = new Item();
c.inventory[58] = new Item(ItemID.PlatinumCoin);
Reject(request, FerResult.Insufficient);
c.inventory = full;
full[19] = new Item(ItemID.StoneBlock);
Reject(request, FerResult.NoRoom);
Dispatch(0, request[..^1]);
Dispatch(0, [12, .. request[1..], 0]);
Dispatch(0, [.. request[..^1], 3]);
Dispatch(0, [.. request[..^2], 255, 2]);
Check(Cash(a.inventory) == 3000000, "Rejected truncated, extended, invalid tier and NPC");
Dispatch(0, request);
string expected = Snapshot(a.inventory);
Check(Cash(a.inventory) == 2000000 && Cash(b.inventory) == 3000000, "Only sender debited");
var result = ((Capture)Netplay.Clients[0].Socket).Frame;
Check(result is { Length: 113 } && result[4] == (byte)PacketType.FerAirdropResult, "Platinum result");
Dispatch(0, request);
Dispatch(0, result);
Check(Snapshot(a.inventory) == expected, "No replay or wrong-direction grant");
Dispatch(0, [.. request[..5], 2, .. request[6..]]);
Check(Snapshot(a.inventory) == expected && ((Capture)Netplay.Clients[0].Socket).Frame[12] == (byte)FerResult.Busy,
    "Rapid second order");
Dispatch(1, request);
Check(Cash(b.inventory) == 2000000, "Independent simultaneous player");
Netplay.Clients[1].Socket = new Capture();
Dispatch(1, [.. request[..^1], 1]);
Check(Cash(b.inventory) == 1950000, "New connection can restart its sequence");
Main.netMode = NetmodeID.MultiplayerClient;
Main.myPlayer = 0;
var client = Make(0);
var pending = typeof(FerTransaction).GetField("pending", Hidden);
var order = Activator.CreateInstance(Nullable.GetUnderlyingType(pending.FieldType), 1, (byte)7, (byte)2);
pending.SetValue(client.GetModPlayer<FerTransaction>(), order);
for (int i = 13; i < result.Length; i += 5)
{
    int item = BitConverter.ToUInt16(result, i);
    ContentSamples.ItemsByType[item] = new Item(item);
}
Dispatch(256, request);
Dispatch(256, [.. result[..4], 150, .. result[5..]]);
Check(Cash(client.inventory) == 3000000 && FerTransaction.Busy, "Retired receipt ignored");
Dispatch(256, result[..^1]);
Dispatch(256, [.. result[..^1], 8]);
Check(Cash(client.inventory) == 3000000 && FerTransaction.Busy, "Malformed client frames");
Dispatch(256, result);
Check(Snapshot(client.inventory) == expected && !FerTransaction.Busy, "Identical client grant");
Dispatch(256, result);
Check(Snapshot(client.inventory) == expected, "Receipt consumed once");
var bystander = Make(1);
Main.myPlayer = 1;
Dispatch(256, result);
Check(Cash(bystander.inventory) == 3000000, "Observer received someone else's delivery");
Main.myPlayer = 0;
client = Make(0);
pending.SetValue(client.GetModPlayer<FerTransaction>(), order);
client.inventory[50] = new Item(ItemID.Diamond);
string replaced = Snapshot(client.inventory);
Dispatch(256, result);
Check(Snapshot(client.inventory) == replaced && !FerTransaction.Busy, "Concurrent spend must cancel the batch");
Main.ServerSideCharacter = true;
client = Make(0);
pending.SetValue(client.GetModPlayer<FerTransaction>(), order);
Dispatch(256, result);
Check(Cash(client.inventory) == 3000000 && !FerTransaction.Busy, "Server character cannot be charged twice");
Main.ServerSideCharacter = false;
Main.netMode = NetmodeID.SinglePlayer;
FerTransaction.Request(7, 0);
FerTransaction.Request(7, 1);
Check(Cash(client.inventory) == 2945000, "Single-player transactions at a paused frame");
Console.WriteLine("PASS sender validation, rejection, dual players, reconnect, receipt, replay, malformed packets, owner and observer, SSC and SP");

sealed class Capture : ISocket
{
    public byte[] Frame;
    public bool IsConnected() => true;
    public void AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state = null) =>
        Frame = data[offset..(offset + size)];
    public void Close() { }
    public void Connect(Terraria.Net.RemoteAddress address) => throw new NotSupportedException();
    public void AsyncReceive(byte[] data, int offset, int size, SocketReceiveCallback callback, object state = null) => throw new NotSupportedException();
    public bool IsDataAvailable() => false;
    public void SendQueuedPackets() { }
    public bool StartListening(SocketConnectionAccepted callback) => false;
    public void StopListening() { }
    public Terraria.Net.RemoteAddress GetRemoteAddress() => null;
}
