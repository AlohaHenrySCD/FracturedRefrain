using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Walls;

public sealed class LibraryVaultWall : ModWall
{
    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(203, 205, 194), CreateMapEntryName());
    }

    public override void KillWall(int i, int j, ref bool fail)
    {
        if (!GrandLibraryWorldSystem.DownedBlankNotebook)
            fail = true;
    }

    public override bool CanExplode(int i, int j) => GrandLibraryWorldSystem.DownedBlankNotebook;
}
