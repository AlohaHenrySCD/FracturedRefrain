using System.IO;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Tools;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class PacketHandler
{
    internal static void Request(PacketType type, AzureLoongFate choice = AzureLoongFate.None)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Dispatch(Main.LocalPlayer, type, choice);
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        if (type == PacketType.AzureLoongFateChoice)
            packet.Write((byte)choice);
        packet.Send();
    }

    internal static void Handle(BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers)
            return;

        // tML passes the entire MessageBuffer. Its Length includes unrelated packets.
        // Read the frame size before consuming any payload (ushort, message ID, mod ID).
        Stream stream = reader.BaseStream;
        long start = stream.Position;
        int header = 3 + (ModNet.NetModCount < 256 ? 1 : 2);
        if (start < header)
            return;
        stream.Position -= header;
        int size = reader.ReadUInt16() - header;
        stream.Position = start;
        if (size is not (1 or 2 or 5) || start + size > stream.Length)
            return;

        PacketType type = (PacketType)reader.ReadByte();
        if (type == PacketType.NeutroniumDismantle)
        {
            if (size == 5)
                NeutroniumDismantler.TryDismantle(Main.player[whoAmI], reader.ReadInt16(), reader.ReadInt16());
            return;
        }
        if (size != (type == PacketType.AzureLoongFateChoice ? 2 : 1))
            return;
        Dispatch(Main.player[whoAmI], type, size == 2 ? (AzureLoongFate)reader.ReadByte() : AzureLoongFate.None);
    }

    private static void Dispatch(Player player, PacketType type, AzureLoongFate choice)
    {
        switch (type)
        {
            case PacketType.AzureLoongFateChoice:
                AzureLoongWorldSystem.Choose(player, choice);
                break;
            case PacketType.AzureLoongSparRequest:
                AzureLoongWorldSystem.Spar(player);
                break;
        }
    }
}
