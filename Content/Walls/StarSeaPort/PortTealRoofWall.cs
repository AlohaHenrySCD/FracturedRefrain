using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortTealRoofWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(63, 123, 136));
    }
}
