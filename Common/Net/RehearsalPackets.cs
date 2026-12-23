using System;
using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Net;

internal static class RehearsalPackets
{
    // A reconnect hint, never an authority or a persistent character ID.
    private static readonly long ticket = Random.Shared.NextInt64(1, long.MaxValue);

    internal static void Join(NPC fer)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            RehearsalSystem.Join(Main.LocalPlayer, fer, ticket);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = Start(PacketType.RehearsalJoin);
            packet.Write((byte)fer.whoAmI);
            packet.Write(ticket);
            packet.Send();
        }
    }

    internal static void Place(Player player, int x, int y)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            player.GetModPlayer<BounceBellPlayer>().Place(x, y);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
            SendPoint(PacketType.BellPlace, x, y, -1);
        }
    }

    internal static void Bounce(Player player)
    {
        if (Main.netMode == NetmodeID.Server)
            SendPoint(PacketType.BellBounce, (int)(player.Bottom.X / 16), (int)(player.Bottom.Y / 16), player.whoAmI);
    }

    private static ModPacket Start(PacketType type)
    {
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        return packet;
    }

    private static void SendPoint(PacketType type, int x, int y, int recipient)
    {
        ModPacket packet = Start(type);
        packet.Write((short)x);
        packet.Write((short)y);
        packet.Send(recipient);
    }

    internal static void Handle(BinaryReader reader, int sender, PacketType type, int size)
    {
        if (Main.netMode == NetmodeID.Server && (uint)sender < Main.maxPlayers && Netplay.Clients[sender].State == 10)
        {
            Player player = Main.player[sender];
            if (!player.active || player.dead || player.ghost || player.CCed || player.noItems)
                return;
            if (type == PacketType.RehearsalJoin && size == 10)
            {
                int index = reader.ReadByte();
                long id = reader.ReadInt64();
                if (index < Main.maxNPCs && id > 0)
                    RehearsalSystem.Join(player, Main.npc[index], id);
            }
            else if (type == PacketType.BellPlace && size == 5)
                player.GetModPlayer<BounceBellPlayer>().Place(reader.ReadInt16(), reader.ReadInt16());
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && type == PacketType.BellBounce && size == 5)
        {
            int x = reader.ReadInt16(), y = reader.ReadInt16();
            Player player = Main.LocalPlayer;
            if (player.active && !player.dead && !player.ghost && WorldGen.InWorld(x, y, 1) &&
                player.WithinRange(new(x * 16 + 8, y * 16 + 8), 160f))
                BounceBellPlayer.Launch(player);
        }
    }
}
