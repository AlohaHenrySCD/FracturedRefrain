using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortCliffRockBlock : PortTile
{
    public override void SetStaticDefaults() => Masonry(new Color(183, 180, 163));
}
