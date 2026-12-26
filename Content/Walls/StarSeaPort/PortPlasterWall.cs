using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortPlasterWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(207, 193, 174));
    }
}
