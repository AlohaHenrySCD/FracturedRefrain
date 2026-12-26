using FracturedRefrain.Common.StarSeaPort;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortHarborLantern : PortLight
{
    public override void SetStaticDefaults() => Lamp(2, FixtureMount.Ceiling);
}
