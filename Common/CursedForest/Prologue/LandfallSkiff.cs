using FracturedRefrain.Common.CursedForest.Landscape;
using Terraria;

namespace FracturedRefrain.Common.CursedForest.Prologue;

// Each frame occupies 45 × 26 ordinary 16 px cells with two-pixel gutters.
public sealed class LandfallSkiff() : ForestFixture(45, 26, true)
{
    public override string LocalizationCategory => "ForestPrologue.Tiles";

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        int frame = (int)(Main.GameUpdateCount / 9 % 6);
        tileFrameX += (short)(frame % 2 * Width * 18);
        tileFrameY += (short)(frame / 2 * Height * 18);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting)
            return;
        Tile cell = Main.tile[i, j];
        (r, g, b) = (cell.TileFrameX / 18, cell.TileFrameY / 18) switch
        {
            (1, 20) or (29, 19) or (34, 7) or (39, 18) => (1.28f, .71f, .34f),
            (34, 18) or (20, 10) => (1.15f, .88f, .48f),
            (4, 19) => (.52f, 1.03f, .97f),
            (12 or 26, 8 or 14) => (.76f, .79f, .78f),
            (8 or 18 or 28, 23) or (22, 0) => (.88f, .64f, .47f),
            _ => (0f, 0f, 0f)
        };
    }
}
