using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles;

public sealed class FirmamentShardTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileLighted[Type] = true;
        HitSound = SoundID.Shatter;
        DustType = DustID.BlueCrystalShard;
        AddMapEntry(new Color(113, 222, 242), CreateMapEntryName());
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.12f;
        g = 0.34f;
        b = 0.42f;
    }

    // Four columns for the horizontal joins and four rows for the vertical joins.
    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
    {
        bool Joined(int x, int y) => Main.tile[x, y].HasTile && Main.tile[x, y].TileType == Type;
        Tile tile = Main.tile[i, j];
        tile.TileFrameX = (short)((Joined(i - 1, j) ? 18 : 0) + (Joined(i + 1, j) ? 36 : 0));
        tile.TileFrameY = (short)((Joined(i, j - 1) ? 18 : 0) + (Joined(i, j + 1) ? 36 : 0));
        return false;
    }
}
