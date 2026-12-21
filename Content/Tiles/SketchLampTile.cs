using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchLampTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLighted[Type] = true;
        TileID.Sets.FramesOnKillWall[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
        AddMapEntry(new Color(248, 214, 132), CreateMapEntryName());

        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style1x1);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorWall = true;
        data.LavaDeath = false;
        TileObjectData.addTile(Type);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode != NetmodeID.Server)
            (r, g, b) = (0.94f, 0.90f, 0.80f);
    }
}
