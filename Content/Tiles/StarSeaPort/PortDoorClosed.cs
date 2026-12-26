using FracturedRefrain.Common.StarSeaPort;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortDoorClosed : PortDoor
{
    public override void SetStaticDefaults()
    {
        Main.tileBlockLight[Type] = Main.tileSolid[Type] = true;
        TileID.Sets.NotReallySolid[Type] = TileID.Sets.DrawsWalls[Type] = true;
        TileID.Sets.OpenDoorID[Type] = ModContent.TileType<PortDoorOpen>();
        AdjTiles = [TileID.ClosedDoor];
        DoorData(open: false);
    }
}
