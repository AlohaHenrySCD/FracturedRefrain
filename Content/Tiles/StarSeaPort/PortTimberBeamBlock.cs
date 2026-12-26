using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortTimberBeamBlock : PortTile
{
    public override void SetStaticDefaults() => Masonry(new Color(122, 77, 50), Terraria.ID.DustID.WoodFurniture);
}
