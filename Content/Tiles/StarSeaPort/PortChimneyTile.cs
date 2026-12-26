using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortChimneyTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(217, 206, 184));
        Fixture(2, 3, FixtureMount.Floor);
    }

    public override void DrawEffects(int i, int j, Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch,
        ref Terraria.DataStructures.TileDrawInfo drawData)
    {
        if (Main.netMode == NetmodeID.Server || Main.gamePaused)
            return;
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX != 0 || tile.TileFrameY != 0 || !Main.rand.NextBool(12))
            return;
        Dust smoke = Dust.NewDustPerfect(new Vector2(i * 16 + 16, j * 16), DustID.Smoke,
            new Vector2(Main.windSpeedCurrent * .8f, -1.1f), 150, Color.FloralWhite, 1.1f);
        smoke.noGravity = true;
    }
}
