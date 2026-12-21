using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchChandelierTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileLighted[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
        AddMapEntry(new Color(255, 223, 148), CreateMapEntryName());
        TileObjectData data = FurnitureData(TileObjectData.Style3x3);
        data.Origin = new Point16(1, 0);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorTop = new AnchorData(AnchorType.SolidTile | AnchorType.SolidSide, 1, 1);
        TileObjectData.addTile(Type);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode != NetmodeID.Server && Main.tile[i, j].TileFrameY >= 18)
            (r, g, b) = (1f, 0.93f, 0.76f);
    }
}
