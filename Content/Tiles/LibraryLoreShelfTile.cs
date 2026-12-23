using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class LibraryLoreShelfTile : LibraryFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        AdjTiles = new[] { (int)TileID.Bookcases };
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Main.LocalPlayer.GetModPlayer<PrehardmodeCluesPlayer>().Browse(i, j);
        return true;
    }
}
