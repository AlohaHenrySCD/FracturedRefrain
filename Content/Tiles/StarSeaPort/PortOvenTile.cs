using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortOvenTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(168, 114, 75));
        Main.tileLighted[Type] = true;
        AdjTiles = [TileID.CookingPots];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
        Fixture(3, 3, FixtureMount.Floor);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX == 18 && tile.TileFrameY == 18)
            (r, g, b) = (.86f, .4f, .16f);
    }
}
