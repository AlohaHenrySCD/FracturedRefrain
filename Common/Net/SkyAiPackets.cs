using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class SkyAiPackets
{
    internal static void Handle(BinaryReader reader, int sender, PacketType type, int size)
    {
        if (!SkyAiWorldSystem.IsSkyAiWorld ||
            (type is PacketType.GlitchAltarPlace or PacketType.GlitchKingSync) && !SkyAiWorldSystem.InSky)
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (type == PacketType.GlitchKingSync && size == 7)
                GlitchAltarSystem.Receive((AltarReply)reader.ReadByte(), reader.ReadByte(), reader.ReadInt32());
            if (type == PacketType.SkyAiEvent && size == 19)
                SkyAiEncounterSystem.Receive(new((SkyAiKind)reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32(),
                    reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32()));
            return;
        }
        if (Main.netMode != NetmodeID.Server || (uint)sender >= Main.maxPlayers)
            return;
        if (type == PacketType.GlitchAltarPlace && size == 10)
            GlitchAltarSystem.Request(sender, (AltarOp)reader.ReadByte(), reader.ReadByte(), reader.ReadByte(),
                reader.ReadUInt16(), reader.ReadInt32());
        if (type == PacketType.SkyAiChallenge && size == 7)
            SkyAiEncounterSystem.TryChallenge(Main.player[sender], (SkyAiKind)reader.ReadByte(), reader.ReadByte(), reader.ReadInt32());
        if (type == PacketType.SkyAiAck && size == 11)
            SkyAiEncounterSystem.Acknowledge(sender, (SkyAiKind)reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadByte());
    }

    internal static void Altar(AltarOp op, byte orb, byte slot, ushort stack, int id)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket p = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        p.Write((byte)PacketType.GlitchAltarPlace);
        p.Write((byte)op);
        p.Write(orb);
        p.Write(slot);
        p.Write(stack);
        p.Write(id);
        p.Send();
    }

    internal static void Reply(int recipient, AltarReply op, byte orb, int id)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket p = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        p.Write((byte)PacketType.GlitchKingSync);
        p.Write((byte)op);
        p.Write(orb);
        p.Write(id);
        p.Send(recipient);
    }

    private static ModPacket Start(PacketType type, SkyAiKind k)
    {
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        packet.Write((byte)k);
        return packet;
    }

    internal static void Challenge(SkyAiKind k, byte source, int observed)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket p = Start(PacketType.SkyAiChallenge, k);
        p.Write(source);
        p.Write(observed);
        p.Send();
    }

    internal static void Send(int recipient, SkyAiEvent e)
    {
        if (Main.netMode == NetmodeID.SinglePlayer && recipient == Main.myPlayer)
            SkyAiEncounterSystem.Receive(e);
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket p = Start(PacketType.SkyAiEvent, e.Kind);
        p.Write(e.Id);
        p.Write(e.Q);
        p.Write(e.Op);
        p.Write(e.A);
        p.Write(e.B);
        p.Send(recipient);
    }

    internal static void Ack(SkyAiEvent e, byte result)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            SkyAiEncounterSystem.Acknowledge(Main.myPlayer, e.Kind, e.Id, e.Q, result);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket p = Start(PacketType.SkyAiAck, e.Kind);
        p.Write(e.Id);
        p.Write(e.Q);
        p.Write(result);
        p.Send();
    }
}
