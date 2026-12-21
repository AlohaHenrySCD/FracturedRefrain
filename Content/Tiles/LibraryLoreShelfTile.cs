using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class LibraryLoreShelfTile : LibraryFurniture
{
    private int page;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        AdjTiles = new[] { (int)TileID.Bookcases };
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        GrandLibraryWorldSystem.Tell(Main.LocalPlayer, "Lore" + page);
        page = (page + 1) % 9;
        return true;
    }
}
