using FracturedRefrain.Common.Systems;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchWorkbenchTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Tabletop(TileObjectData.Style2x1, TileID.WorkBenches, [18]);
    }
}
