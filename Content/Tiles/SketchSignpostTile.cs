using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchSignpostTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        TileID.Sets.FramesOnKillWall[Type] = true;
        AddMapEntry(new Color(201, 103, 103), CreateMapEntryName());

        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style2x2);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorWall = true;
        data.StyleHorizontal = true;
        data.StyleWrapLimit = 4;
        data.LavaDeath = false;
        TileObjectData.addTile(Type);
    }
}
