using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortInnSignTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(233, 196, 106));
        Fixture(3, 3, FixtureMount.Ceiling);
    }
}
