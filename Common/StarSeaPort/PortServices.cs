using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.NPCs.Town.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.StarSeaPort.PortResident;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortServices : ModPlayer
{
    internal enum Action : byte { Mark, Register, Inspect, Repair, Residents, Certify }
    private enum Result : byte { Intact, Quote, Paid, Poor, Blocked }
    private Point first, second;
    private int quote;
    private static PortServices Local => Main.LocalPlayer.GetModPlayer<PortServices>();
    internal static bool Quoted => Local.quote > 0;
    internal static void ResetQuote() => Local.quote = 0;

    public override void Load()
    {
        PacketHandler.Register(PacketType.PortServiceRequest, ReceiveRequest);
        PacketHandler.Register(PacketType.PortRepairResult, ReceiveResult);
    }

    public override void OnEnterWorld()
    {
        quote = 0;
        first = second = default;
        if (FirmamentPort.EndlessSea && Player.whoAmI == Main.myPlayer && Main.netMode != NetmodeID.Server)
            Main.NewText(Text("Arrival"), Color.Wheat);
    }

    internal static void Request(Action action, Point point = default)
    {
        if (Main.netMode == NetmodeID.Server || !FirmamentPort.Active)
            return;
        if (action == Action.Register)
            Main.npcChatText = Text("Directions");
        int count = action == Action.Repair ? Local.quote : 0;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Local.Handle(action, point, count);
            return;
        }
        ModPacket packet = Local.Mod.GetPacket();
        packet.Write((byte)PacketType.PortServiceRequest);
        packet.Write((byte)action);
        if (action == Action.Mark)
        {
            packet.Write((short)point.X);
            packet.Write((short)point.Y);
        }
        else
            packet.Write(count);
        packet.Send();
    }

    private static void ReceiveRequest(BinaryReader reader, int who, int size)
    {
        if (Main.netMode != NetmodeID.Server || size != 6 || (uint)who >= Main.maxPlayers ||
            !SkyAiEncounterSystem.Alive(Main.player[who]))
            return;
        Action action = (Action)reader.ReadByte();
        if (action > Action.Certify)
            return;
        Point mark = action == Action.Mark ? new Point(reader.ReadInt16(), reader.ReadInt16()) : default;
        int count = action == Action.Mark ? 0 : reader.ReadInt32();
        if (action == Action.Repair ? count <= 0 : count != 0)
            return;
        Main.player[who].GetModPlayer<PortServices>().Handle(action, mark, count);
    }

    private void Handle(Action action, Point mark, int count)
    {
        if (!FirmamentPort.Active || !SkyAiEncounterSystem.Alive(Player) || Player.CCed || Player.noItems)
            return;
        if (action == Action.Mark)
        {
            if (InBounds(mark) && Player.WithinRange(mark.ToWorldCoordinates(24, 32), 112f))
                Mark(mark);
            return;
        }
        if (Player.TalkNPC is not { active: true, life: > 0 } npc || !Player.WithinRange(npc.Center, 180f))
            return;
        if (action == Action.Residents && npc.ModNPC is PortResidentManagerNPC)
            PortResidentRegistry.Review(this);
        if (action == Action.Certify && npc.ModNPC is PortShipwrightNPC)
            ShipyardUpgradeRegistry.Inspect(this);
        if (action == Action.Register && npc.ModNPC is PortDoorRegistrarNPC)
            RegisterPair();
        if (action is Action.Inspect or Action.Repair && npc.ModNPC is PortMasterNPC)
            Inspect(count);
    }

    internal static bool InBounds(Point door) =>
        door.X >= PortCurrent.Left && door.X + 3 <= PortCurrent.Right && door.Y >= 500 && door.Y + 4 < FirmamentPort.Floor;

    private static bool Available(Point p) => InBounds(p) && !PortRegistry.Partner(p, out _) && PortPassage.Usable(p);

    private void Mark(Point door)
    {
        if (!Available(door))
        {
            Tell("Threshold");
            return;
        }
        if (door == first || door == second)
        {
            first = second = default;
            Tell("Cleared");
        }
        else if (first == default || second != default)
        {
            first = door;
            second = default;
            Tell("Marked", door.X, door.Y);
        }
        else
        {
            second = door;
            Tell("Ready", first.X, first.Y, second.X, second.Y);
        }
    }

    private void RegisterPair()
    {
        var pairs = PortTown.Pairs;
        bool changed = false;
        for (int i = pairs.Count - 2; i >= 0; i -= 2)
            if (!PortPassage.Intact(pairs[i]) || !PortPassage.Intact(pairs[i + 1]))
            {
                pairs.RemoveRange(i, 2);
                changed = true;
            }
        if (second != default)
        {
            if (Available(first) && Available(second) && first != second)
            {
                pairs.Add(first);
                pairs.Add(second);
                changed = true;
                Tell("Registered", first.X, first.Y, second.X, second.Y);
            }
            else
                Tell("Unavailable");
            first = second = default;
        }
        if (changed)
            PortTown.Broadcast();

        Tell("Routes", pairs.Count / 2);
        foreach (PortSite site in PortRegistry.Sites)
            for (int i = 0; i < site.Doors.Length; i += 2)
                Route(site.Doors[i], site.Doors[i + 1]);
        for (int i = 0; i < pairs.Count; i += 2)
            Route(pairs[i], pairs[i + 1]);
    }

    private void Route(Point a, Point b) =>
        Tell(PortPassage.Usable(a) && PortPassage.Usable(b) ? "Route" : "BrokenRoute", a.X, a.Y, b.X, b.Y);

    internal void Tell(string key, params object[] args)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey("Mods.FracturedRefrain.StarSeaPort." + key, args),
                Color.Wheat, Player.whoAmI);
        else
            Main.NewText(Text(key, args), Color.Wheat);
    }

    // Vanilla Player.BuyItem can lose split platinum/gold coins when making
    // change runs out of empty slots. Snapshot all coin-bearing inventories.
    private static bool TryPay(Player player, long price)
    {
        Item[][] pools = [player.inventory, player.bank.item, player.bank2.item, player.bank3.item, player.bank4.item];
        var saved = new Item[pools.Length][];
        for (int p = 0; p < pools.Length; p++)
        {
            int limit = p == 0 ? 58 : pools[p].Length;
            saved[p] = new Item[limit];
            for (int i = 0; i < limit; i++)
                saved[p][i] = pools[p][i].Clone();
        }
        if (player.BuyItem(price))
            return true;
        for (int p = 0; p < pools.Length; p++)
            for (int i = 0; i < saved[p].Length; i++)
                pools[p][i] = saved[p][i];
        return false;
    }

    private void Inspect(int count)
    {
        PortTown.Inspect();
        int holes = PortTown.Missing;
        if (holes == 0)
            Reply(PortTown.BrokenPortal ? Result.Blocked : Result.Intact, 0);
        else if (count != holes || count != quote)
            Reply(Result.Quote, holes);
        else if (!TryPay(Player, Item.buyPrice(silver: holes)))
            Reply(Result.Poor, holes);
        else
        {
            PortTown.Repair();
            Reply(Result.Paid, holes);
        }
    }

    private void Reply(Result result, int count)
    {
        quote = result == Result.Quote ? count : 0;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Show(result, count);
            return;
        }
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)PacketType.PortRepairResult);
        packet.Write((byte)result);
        packet.Write(count);
        packet.Send(Player.whoAmI);
    }

    private static void ReceiveResult(BinaryReader reader, int who, int size)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || size != 6 || !FirmamentPort.Active)
            return;
        Result result = (Result)reader.ReadByte();
        int count = reader.ReadInt32();
        if (result > Result.Blocked || count < 0 || count > 100000 ||
            (result is Result.Intact or Result.Blocked) != (count == 0))
            return;
        // Vanilla ignores incoming SyncEquipment for one's own client-side
        // character. Mirror the authoritative purchase only on its paid receipt.
        if (result == Result.Paid && !Main.ServerSideCharacter)
            TryPay(Main.LocalPlayer, Item.buyPrice(silver: count));
        Local.quote = result == Result.Quote ? count : 0;
        Show(result, count);
    }

    private static void Show(Result result, int count)
    {
        string message = Text("Repair" + result, count);
        if (Main.LocalPlayer.TalkNPC?.ModNPC is PortMasterNPC)
            Main.npcChatText = message;
        else
            Main.NewText(message, Color.Wheat);
    }
}
