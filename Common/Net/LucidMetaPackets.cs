using System.IO;
using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal enum BarAction : byte { Begin, Pull, Drop, Edge, Hearts, Throw }

internal static class LucidMetaPackets
{
    // 0..32 are absolute marble counts. The remaining messages are owner-only events.
    internal const byte Page = 33;
    internal const byte Heal = 34;

    internal static void RequestBar(BarAction action, int index, int type, short x, short aimX, short aimY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidBossBar);
        packet.Write((byte)action);
        packet.Write((short)index);
        packet.Write(type);
        packet.Write(x);
        packet.Write(aimX);
        packet.Write(aimY);
        packet.Send();
    }

    internal static void RequestRetake()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidRetake);
        packet.Send();
    }

    internal static void RequestPage(bool commit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidPage);
        packet.Write((byte)(commit ? 1 : 0));
        packet.Send();
    }

    internal static void Notify(Player recipient, byte result)
    {
        if (Main.netMode != NetmodeID.Server || !LucidSnapshotPlayer.IsEquippedAuthoritative(recipient))
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.LucidMetaResult);
        packet.Write(result);
        packet.Send(recipient.whoAmI);
    }

    internal static void Handle(BinaryReader reader, int whoAmI, PacketType type, int size)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (type == PacketType.LucidMetaResult && size == 2 && (uint)Main.myPlayer < Main.maxPlayers)
                Main.LocalPlayer.GetModPlayer<LucidSnapshotPlayer>().ReceiveMetaResult(reader.ReadByte());
            return;
        }
        if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers ||
            Netplay.Clients[whoAmI].State != 10 || !LucidSnapshotPlayer.IsEquippedAuthoritative(Main.player[whoAmI]))
            return;

        var mp = Main.player[whoAmI].GetModPlayer<LucidSnapshotPlayer>();
        if (type == PacketType.LucidRetake && size == 1)
            mp.ConfirmRetake();
        else if (type == PacketType.LucidBossBar && size == 14)
            mp.HandleBar((BarAction)reader.ReadByte(), reader.ReadInt16(), reader.ReadInt32(),
                reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
        else if (type == PacketType.LucidPage && size == 2)
        {
            byte intent = reader.ReadByte();
            if (intent <= 1)
                mp.HandlePageIntent(intent == 1);
        }
    }
}
