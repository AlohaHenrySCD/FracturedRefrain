using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.CursedForest.Landscape;

// Fixed scenery in the protected forest. Each cell is a native tile, so a
// partly received section never needs to infer or rebuild the rest of a prop.
public abstract class ForestFixture(int width, int height, bool illuminated = false) : ModTile
{
    internal int Width => width;
    internal int Height => height;
    public override string LocalizationCategory => "ForestLandscape.Tiles";

    // Match the 16-pixel cells and 2-pixel gutters used by all forest hotspots.
    // Smart cursor needs physical dimensions even on worldgen-only fixtures.
    internal static void BindInteraction(int type, int wide, int high)
    {
        TileID.Sets.HasOutlines[type] = true;
        TileObjectData data = TileObjectData.newTile;
        data.Width = wide;
        data.Height = high;
        data.Origin = new Point16(wide / 2, high - 1);
        data.CoordinateWidth = 16;
        data.CoordinateHeights = new int[high];
        System.Array.Fill(data.CoordinateHeights, 16);
        data.CoordinatePadding = 2;
        data.StyleHorizontal = true;
        TileObjectData.addTile(type);
    }

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = illuminated;
        Main.tileRope[Type] = this is ForestVine;
        AddMapEntry(illuminated ? new Color(234, 178, 85) : new Color(121, 79, 61), CreateMapEntryName());
    }

    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile t = Main.tile[i, j];
        if (t.IsActuated || ForestWorld.Fighting || t.TileFrameX / 18 % Width != Width / 2 || t.TileFrameY / 18 != Height / 2)
            return;
        (r, g, b) = this switch
        {
            ForestWindow when ForestHomecoming.Shuttered(i) => (.22f, .19f, .32f),
            ForestRosette => (.62f, 1.35f, 1.30f),
            ForestEffigy => (.89f, .52f, 1.04f),
            ForestLantern when t.TileFrameX == 18 => (.39f, 1.19f, 1.16f),
            ForestLantern when t.TileFrameX == 36 => (.86f, .42f, 1.21f),
            ForestSpore or ForestLily => (.52f, .36f, .82f),
            ForestIdol => (.54f, .77f, .68f),
            ForestHearth => (1.30f, .77f, .35f),
            _ => (1.08f, .78f, .42f)
        };
    }
}

public sealed class ForestVine() : ForestFixture(1, 1);
public sealed class ForestStay() : ForestFixture(1, 1);
public sealed class ForestPole() : ForestFixture(1, 1);
public sealed class ForestLantern() : ForestFixture(1, 2, true);
public sealed class ForestFern() : ForestFixture(3, 2);
public sealed class ForestSpore() : ForestFixture(3, 2, true);
public sealed class ForestLily() : ForestFixture(3, 2, true);
public sealed class ForestReed() : ForestFixture(3, 5);
public sealed class ForestSnag() : ForestFixture(5, 4);
public sealed class ForestMantle() : ForestFixture(6, 4);
public sealed class ForestIvy() : ForestFixture(1, 1);
public sealed class ForestBracket() : ForestFixture(3, 3);
public sealed class ForestIdol() : ForestFixture(4, 7, true);
public sealed class ForestHearth() : ForestFixture(4, 3, true);
public sealed class ForestGable() : ForestFixture(5, 4);
public sealed class ForestBanner() : ForestFixture(3, 6);
public sealed class ForestWindow() : ForestFixture(5, 5, true)
{
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (ForestHomecoming.Shuttered(i))
            tileFrameY += 5 * 18;
    }
}
public sealed class ForestRosette() : ForestFixture(9, 9, true);
public sealed class ForestFeast() : ForestFixture(5, 3);
public sealed class ForestLoom() : ForestFixture(5, 4);
public sealed class ForestCupboard() : ForestFixture(4, 4);
public sealed class ForestCot() : ForestFixture(5, 2);
public sealed class ForestEffigy() : ForestFixture(13, 11, true);
public sealed class ForestShield() : ForestFixture(5, 5);
public sealed class ForestPalm() : ForestFixture(3, 3);
public sealed class ForestTangle() : ForestFixture(6, 6);
public sealed class ForestFrieze() : ForestFixture(5, 1);
