using System.IO;
using FracturedRefrain.Common.ShamanGrove;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class GrovePackets
{
    internal static void Load(GrovePlayer state)
    {
        ModPacket packet = HarborPackets.Create(PacketType.GroveLoad);
        packet.Write(state.TalkedMask);
        packet.Write(state.ReceivedEmeraldLeaf);
        packet.Send();
    }

    internal static void Talk(GroveResident resident)
    {
        ModPacket packet = HarborPackets.Create(PacketType.GroveTalk);
        packet.Write((byte)resident.NPC.whoAmI);
        packet.Write(resident.Id);
        packet.Send();
    }

    internal static void Handle(BinaryReader reader, int from, PacketType type, int size)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            if ((uint)from >= Main.maxPlayers || size != 3)
                return;
            int phase = Netplay.Clients[from].State;
            Player player = Main.player[from];
            if (type == PacketType.GroveLoad && phase == 1)
            {
                byte met = reader.ReadByte(), received = reader.ReadByte();
                if (Valid(met, received))
                    player.GetModPlayer<GrovePlayer>().Restore(met, received != 0);
            }
            else if (type == PacketType.GroveTalk && phase == 10)
            {
                int slot = reader.ReadByte(), id = reader.ReadByte();
                if (slot >= Main.maxNPCs || id >= GroveResident.Count ||
                    Main.npc[slot].ModNPC is not GroveResident resident || resident.NPC.whoAmI != slot ||
                    resident.Id != id || !resident.CanTalk(player))
                    return;
                GrovePlayer state = player.GetModPlayer<GrovePlayer>();
                GroveReply reply = state.Talk(resident);
                ModPacket packet = HarborPackets.Create(PacketType.GroveResult);
                packet.Write(resident.Id);
                packet.Write(state.TalkedMask);
                packet.Write(state.ReceivedEmeraldLeaf);
                packet.Write((byte)reply);
                packet.Send(from);
            }
            return;
        }
        // tML delivers server packets through MessageBuffer 256.
        if (Main.netMode != NetmodeID.MultiplayerClient || from != 256 ||
            type != PacketType.GroveResult || size != 5 || !Grove.Active)
            return;
        byte index = reader.ReadByte(), mask = reader.ReadByte(), flag = reader.ReadByte();
        GroveReply result = (GroveReply)reader.ReadByte();
        if (index >= GroveResident.Count || (mask & 1 << index) == 0 || !Valid(mask, flag) ||
            result > GroveReply.Full || result != GroveReply.Normal &&
            (index != GroveResident.Chief || mask != byte.MaxValue || result != GroveReply.Full && flag == 0))
            return;
        Player local = Main.LocalPlayer;
        local.GetModPlayer<GrovePlayer>().Restore(mask, flag != 0);
        if (result != GroveReply.Normal && local.TalkNPC?.ModNPC is GroveResident speaker && speaker.Id == index)
            Main.npcChatText = speaker.GetLocalizedValue(result.ToString());
    }

    private static bool Valid(byte mask, byte flag) => flag == 0 || flag == 1 && mask == byte.MaxValue;
}
