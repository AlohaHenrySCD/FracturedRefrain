using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortBookcaseTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(168, 114, 75));
        Main.tileLighted[Type] = true;
        AdjTiles = [TileID.Bookcases];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
        Fixture(3, 4, FixtureMount.Floor);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX == 36 && tile.TileFrameY == 0)
            (r, g, b) = (.46f, .29f, .12f);
    }
}
