using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortBracketTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(122, 77, 50));
        Fixture(2, 2, FixtureMount.Ceiling, mirrored: true);
    }
}
