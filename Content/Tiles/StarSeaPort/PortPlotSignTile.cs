using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortPlotSignTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(92, 145, 145));
        Fixture(2, 2, FixtureMount.Floor);
    }
}
