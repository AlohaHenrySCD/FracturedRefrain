using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

public abstract class SeaFixture : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLavaDeath[Type] = false;
        AddMapEntry(new Color(72, 79, 111));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool CanDrop(int i, int j) => false;

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (!SeaCamera.Active) return true;
        if (SeaScape.Atlas == null) return !SeaScape.Preparing;
        if (!Main.drawToScreen) return false;

        // Sample just this tile's sprite. The low lip of the wall extends four
        // texels below its collision box to meet the water without a seam.
        int x = i - SeaVisit.Center + 112;
        int y = j - SeaVisit.Deck + 12;
        if ((uint)x >= 224 || (uint)y > 12) return false;
        var rect = new Rectangle(x * 8, SeaContext.AtlasStart + y * 8, 8, y == 12 ? 12 : 8);
        var position = new Vector2(i, j) * 16 - Main.screenPosition;
        spriteBatch.Draw(SeaScape.Atlas, position, rect, Color.White, 0, Vector2.Zero, 2, SpriteEffects.None, 0);
        return false;
    }

    public override void DrawEffects(int i, int j, SpriteBatch batch, ref TileDrawInfo info)
    {
        info.finalColor = Color.White;
    }
}
