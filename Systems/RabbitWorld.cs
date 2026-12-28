using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

public sealed class RabbitWorld : ModSystem
{
    public static bool DownedClockworkRabbit { get; private set; }

    internal static void MarkDefeated()
    {
        if (DownedClockworkRabbit || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        DownedClockworkRabbit = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void ClearWorld() => DownedClockworkRabbit = false;

    public override void SaveWorldData(TagCompound tag)
    {
        if (DownedClockworkRabbit)
            tag[nameof(DownedClockworkRabbit)] = (byte)1;
    }

    public override void LoadWorldData(TagCompound tag) =>
        DownedClockworkRabbit = tag.GetByte(nameof(DownedClockworkRabbit)) != 0;

    public override void NetSend(BinaryWriter writer) => writer.Write(DownedClockworkRabbit);
    public override void NetReceive(BinaryReader reader) => DownedClockworkRabbit = reader.ReadBoolean();
}
