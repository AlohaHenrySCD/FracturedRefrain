using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Items.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

internal static class PassageTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    internal static void Sail(HarborPlayer a, HarborPlayer b, byte target)
    {
        byte from = a.Region, wear = HarborSystem.Wear;
        HarborShip.Handle(b, HarborAction.Course, target);
        HarborShip.Handle(a, HarborAction.Course, (byte)HarborMap.Regions);
        HarborShip.Handle(a, HarborAction.Course, from);
        HarborShip.Handle(a, HarborAction.Sail, 0);
        Check(HarborShip.Docked, "Reject passenger steering, closed routes and old manual helm");
        HarborShip.Handle(a, HarborAction.Course, target);
        HarborShip.Handle(a, HarborAction.Land, 0);
        int voyage = HarborShip.Voyage;
        for (int i = 0; i < 360; i++)
        {
            VoyageStage stage = i < 90 ? VoyageStage.Departing : i < 270 ? VoyageStage.Crossing : VoyageStage.Arriving;
            byte region = i < 180 ? from : target;
            Check(a.Sailing && b.Sailing && a.Region == region && b.Region == region && HarborShip.Region == region &&
                HarborShip.Stage == stage && HarborShip.Frame == (i < 90 ? i : i < 270 ? i - 90 : i - 270) &&
                HarborShip.Voyage == voyage && voyage > 0 && HarborSystem.Wear == wear, $"Voyage {voyage} tick {i}");
            if (i is 40 or 179 or 180 or 302)
            {
                using var wire = new MemoryStream();
                HarborShip.Write(new BinaryWriter(wire));
                Check(wire.Length == 10, "Ship snapshot length");
                Main.netMode = NetmodeID.MultiplayerClient;
                HarborShip.Reset();
                wire.Position = 0;
                HarborPackets.Handle(new BinaryReader(wire), 256, PacketType.HarborShip, 11);
                float start = HarborShip.X;
                for (int j = 0; j < 25; j++)
                    HarborShip.Update();
                Check(HarborShip.Stage == stage && HarborShip.Region == region && HarborShip.Voyage == voyage &&
                    HarborShip.Frame == (i < 90 ? i : i < 270 ? i - 90 : i - 270) &&
                    HarborShip.VisualFrame >= HarborShip.Frame && (i != 40 || HarborShip.X > start) &&
                    (i != 302 || HarborShip.X < start), "Snapshot and client interpolation without authoritative progress");
                Main.netMode = NetmodeID.SinglePlayer;
            }
            if (i <= 15 || i >= 345)
                Check(HarborShip.X == HarborShip.Mooring(region), "Stationary gangplank");
            if (stage == VoyageStage.Crossing)
                Check(HarborShip.X == HarborShip.Marker(region), "Covered crossing");
            HarborShip.Update();
            a.Constrain();
            b.Constrain();
        }
        Check(HarborShip.Docked && !HarborShip.Occupied && HarborShip.Voyage == 0 &&
            HarborSystem.Wear == Math.Min(3, wear + 1), "Settle voyage once");
    }

    internal static void Handover(HarborPlayer a, HarborPlayer b)
    {
        foreach (int ticks in new[] { 150, 179, 180, 300 })
        {
            HarborShip.Reset();
            a.Shore(0);
            b.Shore(0);
            HarborShip.Handle(a, HarborAction.Board, 0);
            HarborShip.Handle(b, HarborAction.Board, 0);
            HarborShip.Handle(a, HarborAction.Course, Grove.Region);
            for (int i = 0; i < ticks; i++)
                HarborShip.Update();
            a.PlayerDisconnect();
            HarborShip.Update();
            Check(!a.Sailing && b.Sailing && HarborShip.Pilot == 1 && !HarborShip.Docked, "Transfer command");
            b.Player.dead = true;
            b.Constrain();
            b.Player.dead = false;
            Check(!b.Sailing && HarborShip.Docked && !HarborShip.Occupied &&
                HarborShip.Region == (ticks + 1 < 180 ? 0 : Grove.Region), "Empty voyage settles at committed port");
        }
        HarborShip.Reset();
        Console.WriteLine("PASS  360 ticks, crew, midpoint, handover and abandoned crossing");
    }

    internal static void ShipyardOrders(HarborSystem system, HarborPlayer a, HarborPlayer b)
    {
        system.ClearWorld();
        HarborSystem.MarkGenerated(true);
        int Price(ModItem item, int type)
        {
            typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(item, new Item(type));
            ContentInstance.Register(item);
            item.SetDefaults();
            Check(item.Item.maxStack > 24 && ShipModRegistry.Match(ShipSlot.Hull, type) == null, "Plain materials");
            return item.Item.value;
        }
        int wood = Price(new TideCedarKeel(), ItemID.Wood);
        int brass = Price(new LighthouseBrassBand(), ItemID.GoldBar);
        int cloth = Price(new StarTideCanvas(), ItemID.Silk);
        Check(wood == Item.buyPrice(gold: 1) && brass == wood * 2 && cloth == brass &&
            24 * wood + 10 * brass + 8 * cloth == Item.buyPrice(gold: 60), "Material prices");
        int[] types = (int[])typeof(HarborResident).GetField("Types", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        types[8] = NPCID.Demolitionist;
        Main.npc[0] = new NPC { active = true, type = types[8], Bottom = HarborResident.Feet(8) };
        foreach (var visit in new[] { a, b })
        {
            visit.OnRespawn();
            visit.Room = 8;
            visit.Player.Bottom = HarborResident.Feet(8);
            var bag = visit.Player.inventory;
            for (int i = 0; i < 50; i++)
                bag[i] = new Item();
            bag[0] = new Item(ItemID.Wood, 9);
            bag[4] = new Item(ItemID.Wood, 17);
            bag[27] = new Item(ItemID.GoldBar, 10);
            bag[49] = new Item(ItemID.Silk, 7);
        }
        var items = a.Player.inventory;
        Check(Shipyard.Reserve(a.Player, HarborAction.Build, 8) == null && items[0].stack == 9 &&
            items[27].stack == 10 && !HarborSystem.Built, "Missing canvas is atomic");
        items[49].stack = b.Player.inventory[49].stack = 8;
        Main.npc[0].active = false;
        Check(Shipyard.Reserve(a.Player, HarborAction.Build, 8) == null, "Closed shop");
        Main.npc[0].active = true;
        var order = Shipyard.Reserve(a.Player, HarborAction.Build, 8);
        Check(order?.Changes.Count == 4 && Shipyard.Reserve(b.Player, HarborAction.Build, 8) == null &&
            !Shipyard.Commit(b.Player, order.Id), "One pending order per world");
        items[4].stack++;
        Check(!Shipyard.Commit(a.Player, order.Id) && !HarborSystem.Built && items[0].stack == 9 &&
            Shipyard.Pending == null, "Stale reservation");
        items[4].stack--;
        Shipyard.Reserve(b.Player, HarborAction.Build, 8);
        b.PlayerDisconnect();
        Check(Shipyard.Pending == null, "Disconnect releases reservation");
        b.Room = 8;
        ShipModRegistry.Register(new ShipMod("test/fin", ItemID.Sapphire, ShipSlot.Hull, "test.effect",
            ShipAnchor.Keel, "deep", null));
        WireOrder(a);
        Check(HarborSystem.Built && !HarborSystem.Core && items[0].IsAir && items[4].stack == 2 &&
            items[27].IsAir && items[49].IsAir && b.Player.inventory[0].stack == 9 &&
            Shipyard.Reserve(b.Player, HarborAction.Build, 8) == null,
            "Only one traveler pays");
        items[3] = new Item(ItemID.Sapphire, 2);
        Check(Shipyard.Reserve(a.Player, HarborAction.Install, 3) == null, "Wrong slot");
        order = Shipyard.Reserve(a.Player, HarborAction.Install, 53);
        Check(Shipyard.Commit(a.Player, order.Id) && ShipModRegistry.Grants("deep") &&
            items[3].stack == 1, "Registered part");
        ShipModRegistry.Set(ShipSlot.Rigging, "missing/old");
        var tag = new TagCompound();
        system.SaveWorldData(tag);
        system.ClearWorld();
        system.LoadWorldData(tag);
        using var bytes = new MemoryStream();
        system.NetSend(new BinaryWriter(bytes));
        bytes.Position = 0;
        system.ClearWorld();
        system.NetReceive(new BinaryReader(bytes));
        Check(ShipModRegistry.Key(ShipSlot.Rigging) == "missing/old" && ShipModRegistry.Active(ShipSlot.Rigging) == null &&
            Shipyard.Reserve(a.Player, HarborAction.Remove, 2) == null && ShipModRegistry.Grants("deep"),
            "Unknown keys round trip through save and WorldData");
        order = Shipyard.Reserve(a.Player, HarborAction.Remove, 1);
        Check(Shipyard.Commit(a.Player, order.Id) && !ShipModRegistry.Grants("deep") &&
            items[0].type == ItemID.Sapphire && items[0].stack == 1, "Return fitting");
        KeyBounds(system);
        ShipModRegistry.Unload();
        system.ClearWorld();
        HarborSystem.MarkGenerated(true);
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = 255;
        Main.ServerSideCharacter = true;
        var inbox = (GroveTests.Inbox)Netplay.Clients[1].Socket;
        inbox.Frames.Clear();
        b.Delay = 0;
        HarborSystem.Handle(b.Player, HarborAction.Build, 8);
        Check(HarborSystem.Built && Shipyard.Pending == null && b.Player.inventory[4].stack == 2 &&
            inbox.Frames.Count(frame => frame[2] == MessageID.SyncEquipment) == 4 &&
            inbox.Frames.Any(frame => frame[2] == MessageID.WorldData), "SSC commits and syncs four slots");
        Main.ServerSideCharacter = false;
        Main.netMode = NetmodeID.SinglePlayer;
        Main.myPlayer = 0;
        Main.npc[0].active = false;
        a.OnRespawn();
        b.OnRespawn();
        Console.WriteLine("PASS  Shipyard prices, split stacks, timeout, death, breach, ordinary and SSC packets, moved items, rollback, full returns, key bounds");
    }

    private static void KeyBounds(HarborSystem system)
    {
        static bool Rejected(string key, int type)
        {
            try
            {
                ShipModRegistry.Register(new ShipMod(key, type, ShipSlot.Bow, "test", null, null, null));
                return false;
            }
            catch (ArgumentException) { return true; }
        }
        foreach (var material in Shipyard.Materials)
            Check(Rejected($"test/{material.Type}", material.Type), "Ship materials cannot be fittings");
        Check(Rejected(new string('船', 43), ItemID.Ruby), "Key limit counts UTF-8 bytes");
        string huge = new('x', 25000), boundary = new('y', ShipModRegistry.MaxKeyBytes);
        var save = new TagCompound();
        system.SaveWorldData(save);
        save.GetCompound("ShipMods")["Bow"] = huge;
        save.GetCompound("ShipMods")["Navigation"] = boundary;
        system.ClearWorld();
        system.LoadWorldData(save);
        using var wire = new MemoryStream();
        system.NetSend(new BinaryWriter(wire));
        var savedAgain = new TagCompound();
        system.SaveWorldData(savedAgain);
        Check(wire.Length < 200 && savedAgain.GetCompound("ShipMods").GetString("Bow") == huge,
            "WorldData omits oversized keys without mutating the save");
        wire.Position = 0;
        system.ClearWorld();
        system.NetReceive(new BinaryReader(wire));
        Check(ShipModRegistry.Key(ShipSlot.Bow) == "" && ShipModRegistry.Key(ShipSlot.Navigation) == boundary &&
            HarborSystem.HasGrove, "Bounded WorldData keeps the remaining fields aligned");

        using var bad = new MemoryStream();
        var writer = new BinaryWriter(bad);
        writer.Write(wire.ToArray(), 0, 5);
        writer.Write(new byte[] { 255, 254, 250 });
        HarborShip.Write(writer);
        foreach (string key in new[] { huge, "", "", boundary })
            writer.Write(key);
        writer.Write((byte)0x86);
        writer.Write((byte)0);
        bad.Position = 0;
        system.ClearWorld();
        system.NetReceive(new BinaryReader(bad));
        Check(HarborSystem.Hull < 3 && HarborSystem.Sail < 4 && HarborSystem.Wear <= 3 &&
            ShipModRegistry.Key(ShipSlot.Bow) == "" && ShipModRegistry.Key(ShipSlot.Navigation) == boundary &&
            HarborSystem.HasGrove, "Bound incoming key and appearance indices");
    }

    private static void WireOrder(HarborPlayer a)
    {
        Main.worldName = "Offline harbor";
        typeof(ModNet).GetMethod("SetModNetDiagnosticsUI", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, [Array.Empty<Mod>()]);
        Main.ActiveWorldFileData = new Terraria.IO.WorldFileData();
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = 255;
        var owner = new GroveTests.Inbox();
        var server = new GroveTests.Inbox();
        Netplay.Connection.Socket = server;
        Netplay.Clients[0] = new RemoteClient { State = 10, Socket = owner };
        Netplay.Clients[1] = new RemoteClient { State = 10, Socket = new GroveTests.Inbox() };
        Array.Fill(Netplay.Clients, new RemoteClient(), 2, Netplay.Clients.Length - 2);
        for (int i = 0; i < NetMessage.buffer.Length; i++)
            NetMessage.buffer[i] = new MessageBuffer { broadcast = i < 2 };
        static void Send(int from, byte[] frame)
        {
            using var stream = new MemoryStream(frame);
            stream.Position = 4;
            PacketHandler.Handle(new BinaryReader(stream), from);
        }
        Send(0, [7, 0, 250, 0, 28, (byte)HarborAction.Service, 8]);
        Check(!HarborSystem.Built, "No free ship through retired service");
        owner.Frames.Clear();
        a.Delay = 0;
        Send(0, [7, 0, 250, 0, 28, (byte)HarborAction.Build, 8]);
        Main.netMode = NetmodeID.MultiplayerClient;
        Main.myPlayer = 0;
        Main.mouseItem = new Item();
        HarborInterface.OpenYard();
        new HarborInterface().UpdateUI(default);
        a.Player.inventory[4].stack++;
        foreach (byte[] row in owner.Frames)
            Send(256, row);
        Check(!Shipyard.Busy && server.Frames.Single()[5] == (byte)HarborAction.Abort, "Owner detects changed slot");
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = 255;
        Send(0, server.Frames.Single());
        Check(Shipyard.Pending == null && !HarborSystem.Built, "Abort bypasses delay");
        a.Player.inventory[4].stack--;
        void ReserveBuild()
        {
            a.Delay = 0;
            Send(0, [7, 0, 250, 0, 28, (byte)HarborAction.Build, 8]);
            Check(Shipyard.Pending?.Owner == a.Player, "Reopen yard after cancellation");
        }
        ReserveBuild();
        for (int i = 0; i < 599; i++)
            Shipyard.Update();
        Check(Shipyard.Pending != null, "Reservation before timeout");
        Shipyard.Update();
        Check(Shipyard.Pending == null && !HarborSystem.Built, "Server timeout at tick 600");
        ReserveBuild();
        var room = HarborCity.Interior(8);
        Main.tile[room.Left, room.Top].ClearTile();
        Shipyard.Update();
        Check(Shipyard.Pending == null && !HarborCity.Intact(8), "Breach cancels order");
        HarborCity.Repair(8);
        ReserveBuild();
        a.Player.dead = true;
        Shipyard.Update();
        a.Player.dead = false;
        Check(Shipyard.Pending == null && !HarborSystem.Built, "Death cancels order");

        var bag = a.Player.inventory;
        byte[] oldFailure = null;
        void Exchange(HarborAction action, byte argument, Action change, bool success = true, bool timeout = false)
        {
            server.Frames.Clear();
            owner.Frames.Clear();
            a.Delay = 0;
            Send(0, [7, 0, 250, 0, 28, (byte)action, argument]);
            Check(Shipyard.Pending != null && a.Delay == 10, $"Quote {action}");
            if (action == HarborAction.Build)
            {
                Check(owner.Frames.Count == 5, "Four rows and seal");
                Send(1, [7, 0, 250, 0, 28, (byte)HarborAction.Build, 8]);
                Check(Shipyard.Pending.Owner == a.Player && !HarborSystem.Built, "Concurrent client");
            }
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            foreach (byte[] row in owner.Frames)
                Send(256, row);
            Check(Shipyard.Busy && server.Frames.Single()[5] == (byte)HarborAction.Ready, "Ready");
            owner.Frames.Clear();
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = 255;
            a.Player.inventory = bag.Select(item => item.Clone()).ToArray();
            Send(0, server.Frames.Single());
            Check(Shipyard.AwaitingApplication && Shipyard.Pending == null && HarborSystem.Built &&
                (action != HarborAction.Build || a.Player.inventory[4].stack == 2), "Ready bypasses delay");
            if (oldFailure != null)
            {
                Send(0, oldFailure);
                Check(Shipyard.AwaitingApplication && HarborSystem.Built, "Ignore previous transaction");
            }
            a.Player.inventory = bag;
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            change();
            server.Frames.Clear();
            var results = owner.Frames.Where(f => f[2] == 250 && f[4] == 28).ToArray();
            if (timeout)
            {
                for (int i = 0; i < 659; i++)
                    Shipyard.Update();
                Check(Shipyard.Busy && !a.CanUseItem(bag[0]), "Lock held until client timeout");
                Shipyard.Update();
                Shipyard.Update();
                Check(!Shipyard.Busy && a.CanUseItem(bag[0]) && new ShipyardPickup().CanPickup(bag[0], a.Player),
                    "Client lock releases independently");
            }
            else
                foreach (byte[] row in results)
                    Send(256, row);
            var receipt = server.Frames.Single(f => f[2] == 250 && f[4] == 28);
            Check(!Shipyard.Busy && receipt[5] == (byte)(success ? HarborAction.Applied : HarborAction.ApplyFailed),
                $"Application receipt {action}");
            int sent = server.Frames.Count;
            var snapshot = bag.Select(item => (item.type, item.stack)).ToArray();
            foreach (byte[] row in results)
                Send(256, row);
            Check(sent == server.Frames.Count && snapshot.SequenceEqual(bag.Select(item => (item.type, item.stack))),
                "Result replay does not mutate inventory");
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = 255;
            Send(1, receipt);
            Check(Shipyard.AwaitingApplication && a.Delay == 10, "Only the owner can settle an order");
            owner.Frames.Clear();
            Send(0, receipt);
            Check(!Shipyard.AwaitingApplication && owner.Frames.Any(f => f[2] == MessageID.WorldData),
                "Receipt bypasses delay and broadcasts state");
            int responses = owner.Frames.Count;
            Send(0, receipt);
            Check(owner.Frames.Count == responses, "Duplicate application receipt ignored");
            if (!success)
                oldFailure = receipt;
        }

        Exchange(HarborAction.Build, 8, () => { }, success: false, timeout: true);
        Check(!HarborSystem.Built && bag[0].stack == 9, "Lost Commit cancels the build");
        Exchange(HarborAction.Build, 8, () =>
        {
            a.Player.dead = true;
            bag[49].TurnToAir();
        }, success: false);
        a.Player.dead = false;
        Check(!HarborSystem.Built && bag[0].stack == 9 && bag[4].stack == 17 && bag[27].stack == 10,
            "Lost material rolls back without partial charges");
        bag[49] = new Item(ItemID.Silk, 8);
        Exchange(HarborAction.Build, 8, () => (bag[21], bag[27]) = (bag[27], bag[21]));
        Check(HarborSystem.Built && bag[21].IsAir && bag[4].stack == 2 &&
            server.Frames.Count(f => f[2] == MessageID.SyncEquipment) == 5 &&
            server.Frames.Any(f => f[2] == MessageID.SyncEquipment && BitConverter.ToInt16(f, 4) == 21),
            "Moved material consumed and original and actual slots synced");

        bag[3] = new Item(ItemID.Sapphire);
        Exchange(HarborAction.Install, 53, () => bag[3].TurnToAir(), success: false);
        Check(ShipModRegistry.Key(ShipSlot.Hull) == "", "Missing fitting rolls back installation");
        bag[3] = new Item(ItemID.Sapphire);
        Exchange(HarborAction.Install, 53, () => (bag[3], bag[6]) = (bag[6], bag[3]));
        Check(ShipModRegistry.Grants("deep") && bag[6].IsAir, "Moved fitting installed");
        Exchange(HarborAction.Remove, 1, () => { }, success: false, timeout: true);
        Check(ShipModRegistry.Grants("deep") && bag[0].IsAir, "Unapplied removal restores the original key");
        Exchange(HarborAction.Remove, 1, () => bag[0] = new Item(ItemID.StoneBlock));
        Check(!ShipModRegistry.Grants("deep") && bag[0].type == ItemID.StoneBlock && bag[1].type == ItemID.Sapphire &&
            server.Frames.Any(f => f[2] == MessageID.SyncEquipment && BitConverter.ToInt16(f, 4) == 1),
            "Occupied return slot preserved and new slot synced");
        Exchange(HarborAction.Install, 51, () => { });
        for (int i = 0; i < 50; i++)
            if (bag[i].IsAir)
                bag[i] = new Item(ItemID.StoneBlock);
        Check(Shipyard.Reserve(a.Player, HarborAction.Remove, 1) == null && ShipModRegistry.Grants("deep"),
            "Full bag rejects removal before approval");
        bag[1].TurnToAir();
        Exchange(HarborAction.Remove, 1, () => bag[1] = new Item(ItemID.StoneBlock));
        Check(!ShipModRegistry.Grants("deep") && bag[1].type == ItemID.StoneBlock &&
            server.Frames.Count(f => f[2] == MessageID.SyncItem) == 1, "Full bag at Commit drops the fitting");
        for (int i = 0; i < 50; i++)
            if (bag[i].type == ItemID.StoneBlock)
                bag[i].TurnToAir();
        Main.myPlayer = 0;
        Main.netMode = NetmodeID.SinglePlayer;
        new HarborInterface().ClearWorld();
    }

    internal static void Landings(HarborSystem system, TagCompound generated, HarborPlayer a, Travel travel)
    {
        system.ClearWorld();
        system.LoadWorldData(generated);
        static void Seal(Point p, int width, bool blocked)
        {
            for (int x = p.X - width; x <= p.X + width; x++)
                for (int y = p.Y - 36; y < p.Y; y++)
                    Main.tile[x, y].LiquidAmount = blocked ? (byte)255 : (byte)0;
        }
        Point pier = HarborMap.Landing(1);
        for (int x = pier.X - 6; x <= pier.X + 6; x++)
            for (int y = pier.Y - 7; y < pier.Y; y++)
                Main.tile[x, y].ResetToType(TileID.Stone);
        Check(a.FindFloor(pier, out Vector2 outside), "Safe ground exists beyond island exits");
        a.Player.position = outside;
        Check(!HarborSystem.Near(a.Player, pier), "Wider search would strand the traveler");
        a.Shore(1);
        Check(a.Region == 0 && HarborSystem.Near(a.Player, HarborCity.Berth), "Blocked island falls back home");
        for (int x = pier.X - 6; x <= pier.X + 6; x++)
            for (int y = pier.Y - 7; y < pier.Y; y++)
                Main.tile[x, y].ClearTile();
        Seal(pier, 4, true);
        a.Shore(1);
        Check(a.Region == 1 && HarborSystem.Near(a.Player, pier) && HarborPlayer.Safe(a.Player.position, a.Player),
            "Keep the traveler on the island if the edge of the interaction circle is clear");
        Seal(pier, 4, false);
        HarborShip.Handle(a, HarborAction.Ferry, 0);
        Check(a.Region == 0, "Ferry works from the alternate landing");
        Seal(HarborCity.Berth, 11, true);
        a.Shore(0);
        Check(a.Region == 0 && !HarborSystem.Near(a.Player, HarborCity.Berth, 10) &&
            HarborPlayer.Safe(a.Player.position, a.Player), "Home pier still searches farther along bridge");
        Seal(HarborCity.Berth, 11, false);
        a.Shore(0);
        HarborShip.Handle(a, HarborAction.Board, 0);
        Check(a.Sailing, "Board before blocked shore");
        foreach (Point p in new[] { HarborCity.Berth, HarborMap.Arrival, HarborMap.ReturnGate })
            Seal(p, 66, true);
        a.Shore(0);
        Check(!a.Sailing && !HarborShip.Occupied && !HarborMap.Active, "Return to main world");
        travel.Enter(0);
        foreach (Point p in new[] { HarborCity.Berth, HarborMap.Arrival, HarborMap.ReturnGate })
            Seal(p, 66, false);
        Console.WriteLine("PASS  Island interaction radius, fallback home, expanded home landing and emergency exit");
    }
}
