using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortMooringBollardTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(196, 147, 63));
        Fixture(2, 2, FixtureMount.Floor);
    }
}
