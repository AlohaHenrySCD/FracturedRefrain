using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.CursedForest.Landscape;

// The first 120 cells form one seamless 12×10 field. The other 120 are
// eight variants of each exposed edge mask, including isolated tips.
public abstract class ForestBlock(Color color, bool natural = false) : ModTile
{
    public override string LocalizationCategory => "ForestLandscape.Tiles";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = Main.tileBlockLight[Type] = true;
        Main.tileLighted[Type] = natural;
        DustType = DustID.WoodFurniture;
        AddMapEntry(color, CreateMapEntryName());
    }

    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
    {
        int border = 0;
        if (natural)
        {
            bool Edge(int x, int y)
            {
                Tile n = Main.tile[x, y];
                return !n.HasTile || (n.TileType != Type &&
                    (this is not ForestBark || n.TileType != ModContent.TileType<ForestRind>()));
            }
            if (Edge(i, j - 1)) border |= 1;
            if (Edge(i - 1, j)) border |= 2;
            if (Edge(i + 1, j)) border |= 4;
            if (Edge(i, j + 1)) border |= 8;
        }

        int frame = border == 0 ? i % 12 + j % 10 * 12 : 120 + (border - 1) * 8 + ((i * 31 ^ j * 19) & 7);
        Tile tile = Main.tile[i, j];
        tile.TileFrameX = (short)(frame % 16 * 18);
        tile.TileFrameY = (short)(frame / 16 * 18);
        return false;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        // Gentle reflected light inside the massive trunks, below daylight.
        (r, g, b) = ForestWorld.Fighting ? (.18f, .14f, .25f) : (.42f, .30f, .29f);
    }
}

public sealed class ForestBark() : ForestBlock(new Color(116, 60, 50), true);
public sealed class ForestRind() : ForestBlock(new Color(73, 40, 50))
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileLighted[Type] = true;
    }
}

public sealed class ForestMaple() : ForestBlock(new Color(216, 109, 46), true);
public sealed class ForestSumac() : ForestBlock(new Color(156, 52, 52), true);
public sealed class ForestDuff() : ForestBlock(new Color(200, 87, 43));
public sealed class ForestLoam() : ForestBlock(new Color(104, 48, 46));
public sealed class ForestShale() : ForestBlock(new Color(61, 45, 65));
public sealed class ForestTimber() : ForestBlock(new Color(170, 98, 58));
public sealed class ForestRuins() : ForestBlock(new Color(119, 92, 106));
public sealed class ForestGlaze() : ForestBlock(new Color(63, 145, 135));
public sealed class ForestThatch() : ForestBlock(new Color(223, 119, 55));
public sealed class ForestOpal() : ForestBlock(new Color(166, 227, 205));

public abstract class ForestWall(Color color, bool open = false) : ModWall
{
    public override string LocalizationCategory => "ForestLandscape.Walls";

    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = open;
        Main.wallHouse[Type] = true;
        Main.wallBlend[Type] = ModContent.WallType<ForestHeartwood>();
        AddMapEntry(color, CreateMapEntryName());
    }

    // The 13×5 field continues through the feathered edge of each 32 px
    // wall frame. Select the same cut after a section is re-framed online.
    public override bool WallFrame(int i, int j, bool randomizeFrame, ref int style, ref int frameNumber)
    {
        Tile tile = Main.tile[i, j];
        tile.WallFrameNumber = 0;
        tile.WallFrameX = i % 13 * 36;
        tile.WallFrameY = j % 5 * 36;
        return false;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting)
            (r, g, b) = (.18f, .15f, .26f);
        else if (this is ForestMud)
            (r, g, b) = ForestWorld.Resolved ? (.30f, .56f, .61f) : (.50f, .25f, .83f);
        else if (!open)
            (r, g, b) = (.49f, .39f, .46f);
    }
}

public sealed class ForestHeartwood() : ForestWall(new Color(72, 40, 49));
public sealed class ForestOldGrowth() : ForestWall(new Color(95, 50, 62), true);
public sealed class ForestHaze() : ForestWall(new Color(96, 53, 69), true);
public sealed class ForestLeaves() : ForestWall(new Color(146, 73, 59), true);
public sealed class ForestMud() : ForestWall(new Color(77, 43, 102));
public sealed class ForestPlanks() : ForestWall(new Color(120, 60, 44));
public sealed class ForestPlaster() : ForestWall(new Color(188, 117, 74));
public sealed class ForestMasonry() : ForestWall(new Color(64, 49, 70));
public sealed class ForestNacre() : ForestWall(new Color(86, 135, 137), true);

public sealed class ForestDeck : ModTile
{
    public override string LocalizationCategory => "ForestLandscape.Tiles";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = Main.tileSolidTop[Type] = true;
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileTable[Type] = true;
        TileID.Sets.Platforms[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(202, 134, 72), CreateMapEntryName());
        TileObjectData data = TileObjectData.newTile;
        data.CoordinateWidth = 16;
        data.CoordinateHeights = [16];
        data.CoordinatePadding = 2;
        data.StyleHorizontal = true;
        data.StyleWrapLimit = data.StyleMultiplier = 27;
        data.UsesCustomCanPlace = false;
        TileObjectData.addTile(Type);
    }

    public override void PostSetDefaults() => Main.tileNoSunLight[Type] = false;
}
