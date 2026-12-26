using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Walls.StarSeaPort;

public sealed class PortBalustradeWall : PortWall
{
    public override void SetStaticDefaults()
    {
        Finish(new Color(159, 104, 66));
        Main.wallLight[Type] = true;
    }

    // Two cells high, stepping one cell per column. Use the four unused
    // center variants for the two halves of each sloped rail. Only inspect
    // adjacent walls so ordinary hammer/removal framing updates both ends.
    public override bool WallFrame(int i, int j, bool randomizeFrame, ref int style, ref int frameNumber)
    {
        base.WallFrame(i, j, randomizeFrame, ref style, ref frameNumber);
        int vertical = style & 9;
        if (vertical is not (1 or 8))
            return true;

        bool upper = vertical == 8;
        int dy = upper ? -1 : 1;
        bool left = Main.tile[i - 1, j + dy].WallType == Type;
        bool right = Main.tile[i + 1, j + dy].WallType == Type;
        if (!left && !right)
        {
            // At the end of the run, the only diagonal is on the other side.
            right = (style & 2) == 0 && Main.tile[i - 1, j - dy].WallType == Type;
            left = (style & 4) == 0 && Main.tile[i + 1, j - dy].WallType == Type;
        }
        if (left != right)
            style = (right == upper ? 16 : 18) + (upper ? 0 : 1);
        return true;
    }
}
