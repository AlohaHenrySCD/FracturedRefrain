using System.IO;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

public sealed class SteelClock : ModSystem
{
    internal const int Cycle = 86400, Night = 54000;
    internal static int Tick { get; private set; }
    private static int elapsed;
    internal static int Display => (Tick + elapsed) % Cycle;

    public override void Load() => PacketHandler.Register(PacketType.SteelClock, Receive);

    internal static void Reset(int tick = 0)
    {
        Tick = tick is >= 0 and < Cycle ? tick : 0;
        elapsed = 0;
    }

    public override void PostUpdateEverything()
    {
        if (!HarborMap.Active || !HarborSystem.HasSteel)
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            elapsed = (elapsed + 1) % Cycle;
            return;
        }
        Tick = (Tick + 1) % Cycle;
        if (Tick % 300 == 0)
            Send();
    }

    internal static void Send(int recipient = -1)
    {
        if (Main.netMode != NetmodeID.Server || !HarborMap.Active || !HarborSystem.HasSteel)
            return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        Write(packet);
        packet.Send(recipient);
    }

    internal static void Write(BinaryWriter writer)
    {
        writer.Write((byte)PacketType.SteelClock);
        writer.Write(Tick);
    }

    private static void Receive(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || sender != 256 || size != 5 || !HarborMap.Active || !HarborSystem.HasSteel)
            return;
        int value = reader.ReadInt32();
        if (value is >= 0 and < Cycle)
            Reset(value);
    }
}
