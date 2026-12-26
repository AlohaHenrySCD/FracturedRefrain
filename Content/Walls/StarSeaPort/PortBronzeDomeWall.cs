using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortBronzeDomeWall : PortWall
{
    public override void SetStaticDefaults() => Finish(new Color(212, 155, 75));
}
