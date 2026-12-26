using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortQuayDrainWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(84, 78, 77));
    }
}
