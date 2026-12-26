using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortDoorOpen : PortDoor
{
    public override void SetStaticDefaults()
    {
        Main.tileNoSunLight[Type] = true;
        TileID.Sets.HousingWalls[Type] = true;
        TileID.Sets.DrawTileInSolidLayer[Type] = true;
        TileID.Sets.CloseDoorID[Type] = ModContent.TileType<PortDoorClosed>();
        AdjTiles = [TileID.OpenDoor];
        RegisterItemDrop(ModContent.ItemType<PortDoorItem>(), 0);
        DoorData(open: true);
    }
}
