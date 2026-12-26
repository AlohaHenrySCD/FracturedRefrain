using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortCliffRockWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(113, 121, 116));
    }
}
