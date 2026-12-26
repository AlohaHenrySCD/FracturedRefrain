using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortRopeCoilTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(168, 114, 75));
        Fixture(2, 2, FixtureMount.Floor);
    }
}
