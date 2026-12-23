using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.SteelShudder;

internal sealed class PhotoFrameTile : ModTile
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLavaDeath[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.GetTileData(TileID.Painting6X4, 0));
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(188, 135, 79), CreateMapEntryName());
    }

    public override bool CanDrop(int i, int j) => false;
    public override void KillMultiTile(int i, int j, int frameX, int frameY) => PhotoFrameEntity.Remove(i, j);

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX != 0 || tile.TileFrameY != 0 || !TileDrawing.IsVisible(tile) ||
            PhotoFrameEntity.At(i, j) is not { } frame || PhotoTextureCache.Get(frame, out Rectangle source) is not { } texture)
            return;
        Vector2 pos = new Vector2(i * 16, j * 16) - Main.screenPosition +
            (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
        spriteBatch.Draw(texture, new Rectangle((int)pos.X + 4, (int)pos.Y + 7, 88, 50), source,
            Lighting.GetColor(i + 2, j + 2));
    }
}
