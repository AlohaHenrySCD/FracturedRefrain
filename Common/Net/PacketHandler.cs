using System.IO;

namespace FracturedRefrain.Common.Net;

internal static class PacketHandler
{
    internal static void Handle(BinaryReader reader, int whoAmI)
    {
        if (reader.BaseStream.Position >= reader.BaseStream.Length)
            return;

        switch ((PacketType)reader.ReadByte())
        {
            case PacketType.Reserved:
            default:
                return;
        }
    }
}
