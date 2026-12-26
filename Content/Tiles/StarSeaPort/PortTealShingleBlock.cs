using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortTealShingleBlock : PortTile
{
    public override void SetStaticDefaults() => Masonry(new Color(72, 142, 150));
}
