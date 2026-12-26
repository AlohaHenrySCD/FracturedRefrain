using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortAwningTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(212, 98, 75));
        Fixture(3, 2, FixtureMount.Wall);
    }
}
