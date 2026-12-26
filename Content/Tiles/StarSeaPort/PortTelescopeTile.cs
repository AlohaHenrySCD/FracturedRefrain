using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortTelescopeTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(233, 196, 106));
        Fixture(2, 3, FixtureMount.Floor, mirrored: true);
    }
}
