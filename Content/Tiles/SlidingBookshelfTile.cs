using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Content.Tiles;

public sealed class SlidingBookshelfTile : LibraryFurniture
{
    private ulong lastTick;
    private float slide;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileLighted[Type] = true;
        TileID.Sets.DrawsWalls[Type] = true;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode != NetmodeID.Server && Main.tile[i, j].TileFrameX == 72)
        {
            r = 0.85f;
            g = 0.41f;
            b = 0.16f;
        }
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (!Main.hardMode)
            Tell(Main.LocalPlayer, "Locked");
        else if (Main.netMode == NetmodeID.SinglePlayer)
            Toggle(Main.LocalPlayer, i, j);
        else
            PacketHandler.RequestLibrary(PacketType.GrandLibraryBookshelfToggle, i, j);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX == 72)
            return true;
        if (lastTick != Main.GameUpdateCount)
        {
            float target = BookshelfOpen ? 1f : 0f;
            if (Main.GameUpdateCount - lastTick > 30)
                slide = target;
            lastTick = Main.GameUpdateCount;
            if (slide != target)
            {
                slide = MathHelper.Clamp(slide + (BookshelfOpen ? 0.05f : -0.05f), 0, 1);
                Dust.NewDust(BookshelfOrigin.ToWorldCoordinates(0, 72), 64, 6, DustID.WoodFurniture);
            }
        }
        Vector2 position = new Vector2(i * 16, j * 16) - Main.screenPosition;
        if (!Main.drawToScreen)
            position += new Vector2(Main.offScreenRange);
        // Leave the red volume at the actual click location after the shelf slides away.
        if (slide > 0 && tile.TileFrameX == 0 && tile.TileFrameY == 36)
            spriteBatch.Draw(TextureAssets.Tile[Type].Value, position,
                new Rectangle(72, 0, 16, 16), Color.White * slide);
        position.X += 64 * MathHelper.SmoothStep(0, 1, slide);
        spriteBatch.Draw(TextureAssets.Tile[Type].Value, position,
            new Rectangle(tile.TileFrameX, tile.TileFrameY, 16, 16), Lighting.GetColor(i, j));
        return false;
    }
}
