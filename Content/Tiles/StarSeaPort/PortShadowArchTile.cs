using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortShadowArchTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(198, 175, 141));
        Main.tileLighted[Type] = true;
        Fixture(3, 4, FixtureMount.Wall);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX == 36 && tile.TileFrameY == 18)
            (r, g, b) = (0.32f, 0.19f, 0.07f);
    }
}
