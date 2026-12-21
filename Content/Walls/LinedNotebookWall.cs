using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Walls;

public sealed class LinedNotebookWall : ModWall
{
    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(218, 207, 187), CreateMapEntryName());
    }

    // Reserve the third variation of the plain center frame for the red margin.
    public override bool WallFrame(int i, int j, bool randomizeFrame, ref int style, ref int frameNumber)
    {
        if (style >= 15 && i % 13 == 0)
        {
            style = 15;
            frameNumber = 2;
        }
        else if (style == 15 && frameNumber == 2)
            frameNumber = 0;
        return true;
    }

    public override void KillWall(int i, int j, ref bool fail)
    {
        if (!GrandLibraryWorldSystem.DownedBlankNotebook)
            fail = true;
    }

    public override bool CanExplode(int i, int j) => GrandLibraryWorldSystem.DownedBlankNotebook;
}
