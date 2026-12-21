using FracturedRefrain.Common.Systems;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchTableTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Tabletop(TileObjectData.Style3x2, TileID.Tables, [16, 18]);
    }
}
