using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchDoorClosedTile : NotebookDoor
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileBlockLight[Type] = Main.tileSolid[Type] = true;
        TileID.Sets.NotReallySolid[Type] = TileID.Sets.DrawsWalls[Type] = true;
        TileID.Sets.OpenDoorID[Type] = ModContent.TileType<SketchDoorOpenTile>();
        AdjTiles = [TileID.ClosedDoor];
        DoorData(open: false);
    }
}
