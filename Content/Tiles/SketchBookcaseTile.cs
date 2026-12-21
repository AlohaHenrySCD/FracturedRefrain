using FracturedRefrain.Common.Systems;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchBookcaseTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Tabletop(TileObjectData.Style3x4, TileID.Bookcases, [16, 16, 16, 16]);
    }
}
