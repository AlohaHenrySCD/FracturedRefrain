using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveBannerTile() : HarborFurniture(3, 6, new(185, 58, 64), hanging: true)
{
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY) => offsetY += Grove.HangingOffset(i, j, Width);
}
