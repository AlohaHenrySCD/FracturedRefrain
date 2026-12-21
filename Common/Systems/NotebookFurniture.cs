using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Systems;

public abstract class NotebookFurniture : NotebookTile
{
    public override bool CanDrop(int i, int j) =>
        GrandLibraryWorldSystem.DownedBlankNotebook || !GrandLibraryWorldSystem.InVault(new Point(i, j));

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        TileID.Sets.DisableSmartCursor[Type] = true;
        DustType = DustID.BorealWood;
    }

    protected TileObjectData FurnitureData(TileObjectData template)
    {
        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(template);
        data.LavaDeath = false;
        data.StyleHorizontal = true;
        return data;
    }

    protected void Tabletop(TileObjectData template, int station, int[] heights)
    {
        Main.tileTable[Type] = Main.tileSolidTop[Type] = true;
        TileID.Sets.IgnoredByNpcStepUp[Type] = true;
        AdjTiles = [station];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
        AddMapEntry(new Color(229, 220, 199), CreateMapEntryName());
        FurnitureData(template).CoordinateHeights = heights;
        TileObjectData.addTile(Type);
    }
}
