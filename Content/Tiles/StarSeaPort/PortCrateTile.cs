using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortCrateTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(143, 90, 46));
        Fixture(2, 2, FixtureMount.Floor);
    }
}
