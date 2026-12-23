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
        if (type == PacketType.HarborRequest && size == 3 && !Main.ServerSideCharacter && HarborSystem.HasArcade)
            HarborArcade.Exchange(Main.LocalPlayer, (HarborAction)reader.ReadByte(), reader.ReadByte());
        else if (type == PacketType.HarborExit && size == 1)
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
            if (visitor.Room < 0 && !visitor.InArcade && !visitor.Sailing && x >= west * 16 && x < east * 16 &&
                y >= HarborMap.Ceiling * 16 && y < HarborMap.Floor * 16)
                visitor.Shift(new(x, y));
        }
        else if (type == PacketType.HarborVisit && size is 5 or 13)
        {
            int id = reader.ReadByte(), room = reader.ReadByte() - 1;
            byte region = reader.ReadByte(), flags = reader.ReadByte();
            if (id >= Main.maxPlayers || room >= HarborMap.Count || region > 2)
                return;
            bool special = (flags & 24) != 0;
            if (special && (!HarborSystem.HasArcade || room >= 0 || region != 0 || flags is not (10 or 14 or 18)))
                return;
            if (size == 13)
            {
                float x = reader.ReadSingle(), y = reader.ReadSingle();
                if (flags is 6 or 14 && region == 0 && Main.player[id].active && float.IsFinite(x) && float.IsFinite(y))
                    Main.player[id].GetModPlayer<HarborPlayer>().ReceiveDoor(room, new(x, y), flags == 14);
                return;
            }
            if (flags > 3 && flags is not (10 or 18) || room >= 0 && ((flags & 1) != 0 || region != 0))
                return;
            Main.player[id].GetModPlayer<HarborPlayer>().ReceiveVisit(room, region, flags);
        }
    }
}
