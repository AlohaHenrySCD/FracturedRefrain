using FracturedRefrain.Common.Harbor;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveTableTile() : HarborFurniture(3, 2, new(178, 102, 65))
{
    protected override void Configure(TileObjectData data)
    {
        Main.tileTable[Type] = Main.tileSolidTop[Type] = true;
        TileID.Sets.IgnoredByNpcStepUp[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
        AdjTiles = [TileID.Tables];
    }
}
