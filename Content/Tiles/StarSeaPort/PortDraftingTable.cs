using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortDraftingTable : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(168, 114, 75));
        Main.tileTable[Type] = Main.tileSolidTop[Type] = true;
        TileID.Sets.IgnoredByNpcStepUp[Type] = true;
        AdjTiles = [TileID.Tables, TileID.WorkBenches];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
        Fixture(4, 3, FixtureMount.Floor);
    }
}
