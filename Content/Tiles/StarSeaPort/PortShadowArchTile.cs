using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortShadowArchTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(105, 100, 96));
        Fixture(3, 4, FixtureMount.Wall);
    }
}
