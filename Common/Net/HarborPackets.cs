using System.IO;
using FracturedRefrain.Common.Harbor;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class HarborPackets
{
    internal static ModPacket Create(PacketType type)
    {
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        return packet;
    }

    internal static void Handle(BinaryReader reader, int from, PacketType type, int size)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            if (type == PacketType.HarborRequest && size == 3)
                HarborSystem.Handle(Main.player[from], (HarborAction)reader.ReadByte(), reader.ReadByte());
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient || !HarborMap.Active)
            return;
        if (type == PacketType.HarborExit && size == 1)
            HarborMap.Travel.Exit();
        else if (type == PacketType.HarborShip && size == 8)
            HarborShip.Read(reader);
        else if (type == PacketType.HarborCurrent && size == 10)
        {
            int id = reader.ReadByte();
            float x = reader.ReadSingle(), y = reader.ReadSingle();
            if (id >= Main.maxPlayers || !float.IsFinite(x) || !float.IsFinite(y))
                return;
            HarborPlayer visitor = Main.player[id].GetModPlayer<HarborPlayer>();
            var (west, east) = HarborMap.Limits(visitor.Region);
            if (visitor.Room < 0 && !visitor.Sailing && x >= west * 16 && x < east * 16 &&
                y >= HarborMap.Ceiling * 16 && y < HarborMap.Floor * 16)
                visitor.Shift(new(x, y));
        }
        else if (type == PacketType.HarborVisit && size == 5)
        {
            int id = reader.ReadByte(), room = reader.ReadByte() - 1;
            byte region = reader.ReadByte(), flags = reader.ReadByte();
            if (id >= Main.maxPlayers || room >= HarborMap.Count || region > 2 || flags > 3 ||
                room >= 0 && ((flags & 1) != 0 || region != 0))
                return;
            HarborPlayer traveler = Main.player[id].GetModPlayer<HarborPlayer>();
            traveler.Room = room;
            traveler.Region = region;
            traveler.Sailing = (flags & 1) != 0;
            traveler.InHarbor = (flags & 2) != 0;
        }
    }
}
