using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortBannerTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(168, 66, 50));
        Fixture(1, 3, FixtureMount.Ceiling, flag: true);
    }
}
