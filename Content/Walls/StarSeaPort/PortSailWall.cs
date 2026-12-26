using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortSailWall : PortWall
{
    public override void SetStaticDefaults() => Finish(new Color(190, 81, 61));
}
