using FracturedRefrain.Common.Harbor;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveFungusTile() : HarborFurniture(3, 2, new(194, 118, 242))
{
    protected override void Configure(TileObjectData data)
    {
        Main.tileLighted[Type] = true;
        data.RandomStyleRange = data.StyleMultiplier = data.StyleWrapLimit = 3;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile t = Main.tile[i, j];
        if (Main.netMode != NetmodeID.Server && t.TileFrameX % (Width * Stride) == Stride && t.TileFrameY == 0)
            (r, g, b) = (.32f, .15f, .48f);
    }
}
