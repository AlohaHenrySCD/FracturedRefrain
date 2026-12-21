using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class LibraryComputerTile : LibraryFurniture
{
    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        GrandLibraryWorldSystem.Tell(Main.LocalPlayer, "Computer");
        return true;
    }
}
