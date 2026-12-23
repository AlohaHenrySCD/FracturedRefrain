using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode;

internal enum ExpeditionAction : byte
{
    Puff = 1, Shift, Survey, Archives, Overlay, Card, Inspect, Register,
    Deploy, Workshop, Refit, Pier, Trail, Watch = 14, Ticket = 15
}

[Flags]
internal enum Record : ushort
{
    None = 0, Captain = 1, Engineer = 2, Notebook = 4,
    West = 8, East = 16, Seam = 32, Archive = 64, Message = 128, Reader = 256,
    Patch = 512, Patrol = 1024, Order = 2048, Doll = 4096, Needle = 8192,
    Watch = 16384, Ticket = 32768
}

public sealed partial class Expedition : ModSystem
{
    internal const string Prefix = "Mods.FracturedRefrain.Inquiry.";
    internal static Record Records { get; private set; }
    private static readonly ulong[] nextUse = new ulong[Main.maxPlayers];
    internal static bool Has(Record flag) => (Records & flag) == flag;
    internal static void Mark(Record flag)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld || Has(flag))
            return;
        Records |= flag;
        InvestigationWorldSystem.ImportEvidence(Records);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void ClearWorld()
    {
        Records = Record.None;
        Array.Clear(nextUse);
        TicketPuzzle.Reset();
        watchDelay = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Records != Record.None)
            tag["HardmodeEvidence"] = (int)Records;
    }
    public override void LoadWorldData(TagCompound tag)
    {
        Records = (Record)tag.GetInt("HardmodeEvidence");
        // A solved overlay in an earlier save already proves possession of the ticket.
        if (Has(Record.Message)) Records |= Record.Ticket;
    }
    public override void NetSend(BinaryWriter writer) => writer.Write((ushort)Records);
    public override void NetReceive(BinaryReader reader) => Records = (Record)reader.ReadUInt16();

    internal static void Request(ExpeditionAction action, byte data = 0, int x = 0, int y = 0)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Handle(Main.LocalPlayer, action, data, x, y);
            return;
        }
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.ExpeditionRequest);
        packet.Write((byte)action);
        packet.Write(data);
        packet.Write((short)x);
        packet.Write((short)y);
        packet.Send();
    }

    internal static bool InReach(Player p, int x, int y) =>
        WorldGen.InWorld(x, y, 5) && p.IsInTileInteractionRange(x, y,
            new TileReachCheckSettings { OverrideXReach = 6, OverrideYReach = 5 });

    internal static void Tell(Player p, string key, params object[] args)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Prefix + key, args), Color.Wheat, p.whoAmI);
        else
            Main.NewText(Language.GetTextValue(Prefix + key, args), Color.Wheat);
    }

    internal static void Handle(Player p, ExpeditionAction action, byte data, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !p.active || p.dead || p.ghost || p.CCed || p.noItems || Main.GameUpdateCount < nextUse[p.whoAmI])
            return;
        nextUse[p.whoAmI] = Main.GameUpdateCount + 6;
        if (action is ExpeditionAction.Puff or ExpeditionAction.Shift)
        {
            if (data != 0 || x != 0 || y != 0 || !Main.hardMode)
                return;
            if (action == ExpeditionAction.Puff)
                Puff.PuffCaptain.Summon(p);
            else
                NightShift.NightShiftSystem.Start(p);
            return;
        }
        if (action is >= ExpeditionAction.Survey and <= ExpeditionAction.Register or
            ExpeditionAction.Watch or ExpeditionAction.Ticket)
        {
            if (Main.hardMode) Investigate(p, action, data, x, y);
            else if (action != ExpeditionAction.Register) Tell(p, "TooEarly");
            return;
        }
        if (action == ExpeditionAction.Pier)
        {
            if (Main.hardMode) Outings.PierLights.Handle(p, data, x, y);
            return;
        }
        if (action == ExpeditionAction.Trail)
        {
            if (Main.hardMode) Outings.TrailRoutes.Handle(p, data, x, y);
            return;
        }
        Visit(p, action, data, x, y);
    }

    private static partial void Investigate(Player player, ExpeditionAction action, byte data, int x, int y);
    static partial void Visit(Player player, ExpeditionAction action, byte data, int x, int y);
}
