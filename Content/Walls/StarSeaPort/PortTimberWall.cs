using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortTimberWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(109, 71, 54));
    }
}
