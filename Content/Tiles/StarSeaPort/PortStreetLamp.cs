using FracturedRefrain.Common.StarSeaPort;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortStreetLamp : PortLight
{
    public override void SetStaticDefaults() => Lamp(4, FixtureMount.Floor);
}
