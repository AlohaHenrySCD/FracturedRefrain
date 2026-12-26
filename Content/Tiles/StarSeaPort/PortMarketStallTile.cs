using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortMarketStallTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(212, 98, 75));
        Fixture(4, 3, FixtureMount.Floor, mirrored: true);
    }
}
