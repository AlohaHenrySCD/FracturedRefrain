using System.IO;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

// Retired stations. Keep the WorldData segment and consume legacy packet 67 snapshots.
public sealed class TrailRoutes : ModSystem
{
    public override void NetSend(BinaryWriter writer) => writer.Write((byte)0);

    public override void NetReceive(BinaryReader reader)
    {
        byte mask = reader.ReadByte();
        for (int i = 0; i < 3; i++)
            if ((mask & (1 << i)) != 0) Receive(reader);
    }

    internal static void Receive(BinaryReader reader) => reader.ReadBytes(31);
}
