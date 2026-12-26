using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortStarVineTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(180, 127, 168));
        Fixture(2, 3, FixtureMount.Ceiling);
    }
}
