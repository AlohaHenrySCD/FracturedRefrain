using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortStarBeaconTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(255, 222, 136));
        Main.tileLighted[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
        Fixture(7, 7, FixtureMount.Ceiling, narrowHook: true);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX is >= 36 and <= 72 && tile.TileFrameY is >= 36 and <= 72)
            (r, g, b) = (1.3f, 1.05f, .65f);
        else
            (r, g, b) = (.8f, .55f, .28f);
    }
}
