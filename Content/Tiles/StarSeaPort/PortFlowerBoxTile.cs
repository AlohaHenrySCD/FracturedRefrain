using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortFlowerBoxTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(215, 164, 196));
        Fixture(2, 2, FixtureMount.Floor);
    }
}
