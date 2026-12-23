using FracturedRefrain.Common.Harbor;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveTotemTile() : HarborLight(3, 5, 1)
{
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile t = Main.tile[i, j];
        if (Main.netMode != NetmodeID.Server && t.TileFrameX == Stride && t.TileFrameY == Stride)
            (r, g, b) = (.28f, .93f, .69f);
    }
}
