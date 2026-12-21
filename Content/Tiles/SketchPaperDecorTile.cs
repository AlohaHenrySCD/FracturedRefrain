using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchPaperDecorTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        AddMapEntry(new Color(159, 186, 208), CreateMapEntryName());
        TileObjectData data = FurnitureData(TileObjectData.Style2x2);
        data.RandomStyleRange = data.StyleMultiplier = data.StyleWrapLimit = 3;
        TileObjectData.addTile(Type);
    }
}
