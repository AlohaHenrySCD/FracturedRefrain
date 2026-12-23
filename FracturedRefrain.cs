using System.IO;
using FracturedRefrain.Common.Net;
using Terraria.ModLoader;

namespace FracturedRefrain;

public sealed class FracturedRefrain : Mod
{
    public override void Unload() => PacketHandler.Clear();

    public override void HandlePacket(BinaryReader reader, int whoAmI)
        => PacketHandler.Handle(reader, whoAmI);
}
