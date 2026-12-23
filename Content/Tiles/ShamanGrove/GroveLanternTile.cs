using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveLanternTile() : HarborLight(3, 4, 2, hanging: true)
{
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY) => offsetY += Grove.HangingOffset(i, j, Width);
}
