using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortArchWindowWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(242, 183, 98));
        Main.wallLight[Type] = true;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        (r, g, b) = (0.55f, 0.34f, 0.15f);
    }
}
