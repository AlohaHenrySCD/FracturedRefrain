using System.IO;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.Systems.SkyAi;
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
            if ((uint)from >= Main.maxPlayers)
                return;
            // Receipts must bypass the interaction cooldown, even if the owner died after Ready.
            if (type == PacketType.HarborRequest && size == 6 && HarborMap.Active)
                Shipyard.Reply(reader, Main.player[from]);
            else if (type == PacketType.HarborRequest && size == 3)
                HarborSystem.Handle(Main.player[from], (HarborAction)reader.ReadByte(), reader.ReadByte());
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient || !HarborMap.Active)
            return;
        if (type == PacketType.HarborRequest && size is 6 or 7 or 19)
            Shipyard.Receive(reader, size);
        else if (type == PacketType.HarborRequest && size == 3 && !Main.ServerSideCharacter && HarborSystem.HasArcade)
            HarborArcade.Exchange(Main.LocalPlayer, (HarborAction)reader.ReadByte(), reader.ReadByte());
        else if (type == PacketType.HarborExit && size == 1)
            HarborMap.Travel.Exit();
        else if (type == PacketType.HarborShip && size == 11)
            HarborShip.Read(reader);
        else if (type == PacketType.HarborCurrent && size == 10)
        {
            int id = reader.ReadByte();
            float x = reader.ReadSingle(), y = reader.ReadSingle();
            if (id >= Main.maxPlayers || !float.IsFinite(x) || !float.IsFinite(y))
                return;
            HarborPlayer visitor = Main.player[id].GetModPlayer<HarborPlayer>();
            var (west, east) = HarborMap.Limits(visitor.Region);
            if (visitor.Room < 0 && !visitor.InAnyArcade && !visitor.Sailing && x >= west * 16 && x < east * 16 &&
                y >= HarborMap.Ceiling * 16 && y < HarborMap.Floor * 16)
                visitor.Shift(new(x, y));
        }
        else if (type == PacketType.HarborVisit && size is 5 or 13)
        {
            int id = reader.ReadByte(), room = reader.ReadByte() - 1;
            byte region = reader.ReadByte(), flags = reader.ReadByte();
            if (id >= Main.maxPlayers || region >= HarborMap.Regions ||
                room >= 0 && !HarborRooms.Belongs(room, region))
                return;
            var visitor = Main.player[id].GetModPlayer<HarborPlayer>();
            bool claude = HarborSystem.HasArcade && room == -1 && region == 0;
            if (size == 13)
            {
                float x = reader.ReadSingle(), y = reader.ReadSingle();
                if ((flags == 6 || flags == 14 && claude) && region == visitor.Region &&
                    Main.player[id].active && float.IsFinite(x) && float.IsFinite(y))
                    visitor.ReceiveDoor(room, new(x, y), flags == 14);
                return;
            }
            bool valid = flags switch
            {
                <= 3 => room < 0 || (flags & 1) == 0,
                10 or 18 => claude,
                34 => room == -1 && region == Grove.Region && HarborSystem.LeafPlaced &&
                    SkyAiWorldSystem.IsSiteOpen(SkyAiKind.Neon),
                _ => false
            };
            if (!valid)
                return;
            visitor.ReceiveVisit(room, region, flags);
        }
    }
}
