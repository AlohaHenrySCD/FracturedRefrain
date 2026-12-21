using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchPinboardTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileID.Sets.FramesOnKillWall[Type] = true;
        AddMapEntry(new Color(201, 103, 103), CreateMapEntryName());
        TileObjectData data = FurnitureData(TileObjectData.Style3x2);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorWall = true;
        data.RandomStyleRange = data.StyleMultiplier = data.StyleWrapLimit = 3;
        TileObjectData.addTile(Type);
    }
}
