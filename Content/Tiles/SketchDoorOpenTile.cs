using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Placeable;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchDoorOpenTile : NotebookDoor
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileNoSunLight[Type] = true;
        TileID.Sets.HousingWalls[Type] = true;
        TileID.Sets.DrawTileInSolidLayer[Type] = true;
        TileID.Sets.CloseDoorID[Type] = ModContent.TileType<SketchDoorClosedTile>();
        AdjTiles = [TileID.OpenDoor];
        RegisterItemDrop(ModContent.ItemType<SketchDoor>(), 0);
        DoorData(open: true);
    }
}
