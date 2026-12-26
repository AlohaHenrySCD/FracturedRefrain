using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.StarSeaPort;

public abstract class PortItem : ModItem
{
    public override string LocalizationCategory => "StarSeaPort.Items";
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
}

public abstract class PortTileItem<T> : PortItem where T : ModTile
{
    public override void SetDefaults() => Item.DefaultToPlaceableTile(ModContent.TileType<T>());
}

public abstract class PortWallItem<T> : PortItem where T : ModWall
{
    public override void SetDefaults() => Item.DefaultToPlaceableWall(ModContent.WallType<T>());
}

public abstract class PortWall : ModWall
{
    public override string LocalizationCategory => "StarSeaPort.Walls";

    protected void Finish(Color color)
    {
        Main.wallHouse[Type] = true;
        AddMapEntry(color, CreateMapEntryName());
    }

    // Windows, grates and rails need their own edge even inside a plaster wall.
    public override bool WallFrame(int i, int j, bool randomizeFrame, ref int style, ref int frameNumber)
    {
        style = (Main.tile[i, j - 1].WallType == Type ? 1 : 0)
            | (Main.tile[i - 1, j].WallType == Type ? 2 : 0)
            | (Main.tile[i + 1, j].WallType == Type ? 4 : 0)
            | (Main.tile[i, j + 1].WallType == Type ? 8 : 0);
        frameNumber = (i + 2 * j) % 3;
        return true;
    }
}

public abstract class PortTile : ModTile
{
    public override string LocalizationCategory => "StarSeaPort.Tiles";

    protected void Masonry(Color color, int dust = DustID.Stone)
    {
        Main.tileSolid[Type] = Main.tileBlockLight[Type] = true;
        DustType = dust;
        AddMapEntry(color, CreateMapEntryName());
    }

    protected void Furniture(Color color)
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        TileID.Sets.DisableSmartCursor[Type] = true;
        DustType = DustID.WoodFurniture;
        AddMapEntry(color, CreateMapEntryName());
    }

    protected enum FixtureMount { Floor, Ceiling, Wall }

    protected void Fixture(int width, int height, FixtureMount mount, bool mirrored = false, bool flag = false, bool narrowHook = false)
    {
        TileObjectData data = TileObjectData.newTile;
        data.Width = width;
        data.Height = height;
        data.Origin = new Point16((width - 1) / 2, mount == FixtureMount.Floor ? height - 1 : 0);
        data.CoordinateWidth = 16;
        data.CoordinateHeights = new int[height];
        System.Array.Fill(data.CoordinateHeights, 16);
        data.CoordinatePadding = 2;
        data.UsesCustomCanPlace = data.StyleHorizontal = true;
        if (mount == FixtureMount.Floor)
            data.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop, width, 0);
        else if (mount == FixtureMount.Ceiling)
            data.AnchorTop = new AnchorData(AnchorType.SolidTile | AnchorType.SolidBottom, narrowHook ? 1 : width, narrowHook ? width / 2 : 0);
        else
            data.AnchorWall = true;

        if (mirrored || flag)
        {
            data.StyleMultiplier = data.StyleWrapLimit = 2;
            if (mirrored)
                data.Direction = TileObjectDirection.PlaceLeft;
            TileObjectData alt = TileObjectData.newAlternate;
            alt.CopyFrom(data);
            if (flag)
            {
                alt.AnchorTop = AnchorData.Empty;
                alt.AnchorBottom = new AnchorData(AnchorType.SolidTile, 1, 0);
                alt.Origin = new Point16(0, height - 1);
            }
            else
                alt.Direction = TileObjectDirection.PlaceRight;
            TileObjectData.addAlternate(1);
        }
        TileObjectData.addTile(Type);
    }
}

public abstract class PortLight : PortTile
{
    protected void Lamp(int height, FixtureMount mount)
    {
        Furniture(new Color(233, 196, 106));
        Main.tileLighted[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
        Fixture(1, height, mount);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.tile[i, j].TileFrameY == 18)
            (r, g, b) = (1f, 0.76f, 0.42f);
    }
}
