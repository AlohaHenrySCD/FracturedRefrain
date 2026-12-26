using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortHoistChain : PortTile
{
    public override void SetStaticDefaults()
    {
        Main.tileRope[Type] = true;
        DustType = DustID.Copper;
        AddMapEntry(new Color(196, 147, 63), CreateMapEntryName());
    }
}
