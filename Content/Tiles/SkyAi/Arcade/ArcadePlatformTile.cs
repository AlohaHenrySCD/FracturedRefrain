using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadePlatformTile : ArcadeTile
{
    internal override Part Piece => Part.Platform;
    protected override Color Tint => new(156, 173, 221);
    protected override float Brightness => 0.12f;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileSolidTop[Type] = Main.tileSolid[Type] = Main.tileTable[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileID.Sets.Platforms[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsDoor);
        AdjTiles = [TileID.Platforms];

        TileObjectData data = TileObjectData.newTile;
        data.CoordinateWidth = 16;
        data.CoordinateHeights = [16];
        data.CoordinatePadding = 2;
        data.StyleHorizontal = true;
        data.StyleWrapLimit = data.StyleMultiplier = 27;
        data.UsesCustomCanPlace = data.LavaDeath = false;
        TileObjectData.addTile(Type);
    }

    public override void PostSetDefaults() => Main.tileNoSunLight[Type] = false;

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Tile t = Main.tile[i, j];
        if (t.TileFrameX < 0 || t.TileFrameX >= 27 * 18 || t.TileFrameY != 0)
            return;
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 pos = new Vector2(i * 16, j * 16) - Main.screenPosition + offset;
        spriteBatch.Draw(TextureAssets.Tile[Type].Value, pos, new Rectangle(t.TileFrameX, 0, 16, 4), LightAt(i, j) * 0.52f);
    }
}
