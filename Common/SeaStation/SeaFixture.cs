using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

public abstract class SeaFixture : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLavaDeath[Type] = false;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        TileID.Sets.CanBeClearedDuringOreRunner[Type] = false;
        TileID.Sets.AvoidedByMeteorLanding[Type] = true;
        AddMapEntry(new Color(72, 79, 111));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => false;
    public override bool Slope(int i, int j) => false;
    public override void KillTile(int i, int j, ref bool fail, ref bool effectOnly, ref bool noItem)
    {
        fail = true;
        noItem = true;
    }

    public override bool CanExplode(int i, int j) => false;
    public override bool CanDrop(int i, int j) => false;

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (!SeaCamera.Active) return true;
        if (SeaScape.Atlas == null) return !SeaScape.Preparing;
        if (!Main.drawToScreen) return false;

        // Each half of the station has its own strip at 16 texels per tile.
        // The lip extends eight pixels below the wall to meet the water.
        int x = i - SeaVisit.Center + 112;
        int y = j - SeaVisit.Deck + 12;
        if ((uint)x >= 224 || (uint)y > 12) return false;
        int start = SeaContext.AtlasStart + x / 112 * SeaContext.StripHeight;
        var rect = new Rectangle(x % 112 * 16, start + y * 16, 16, y == 12 ? 24 : 16);
        if (y < 12 && SeaScape.CloseUp)
        {
            int local = x - SeaContext.Canopy;
            if ((uint)local < 35)
                rect = new Rectangle((local + 1) * 32, SeaContext.DetailStart + y * 32, 32, 32);
            else if ((uint)(x - SeaContext.Cabin) < 15)
                rect = new Rectangle((x - SeaContext.Cabin + SeaContext.Split + 1) * 32, SeaContext.DetailStart + y * 32, 32, 32);
        }
        var position = new Vector2(i, j) * 16 - Main.screenPosition;
        if (!ModContent.GetInstance<SeaBuildingReflections>().Defer(position, rect))
            DrawFixture(spriteBatch, position, rect);
        return false;
    }

    internal static void DrawFixture(SpriteBatch batch, Vector2 position, Rectangle source) =>
        batch.Draw(SeaScape.Atlas, position, source, Color.White, 0, Vector2.Zero,
            16f / source.Width, SpriteEffects.None, 0);

    public override void DrawEffects(int i, int j, SpriteBatch batch, ref TileDrawInfo info)
    {
        info.finalColor = Color.White;
    }
}
