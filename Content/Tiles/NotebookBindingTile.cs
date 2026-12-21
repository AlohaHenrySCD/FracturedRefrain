using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class NotebookBindingTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        SolidBlock(new Color(151, 153, 163));
        DustType = DustID.Silver;
    }
}
