using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class EraserBlockTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        SolidBlock(new Color(223, 152, 164));
        DustType = DustID.PinkSlime;
    }
}
