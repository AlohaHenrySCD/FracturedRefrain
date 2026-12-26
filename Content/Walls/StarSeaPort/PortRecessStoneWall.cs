using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortRecessStoneWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(105, 98, 97));
    }
}
