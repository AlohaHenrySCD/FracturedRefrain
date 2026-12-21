using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchPaperBlockTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        SolidBlock(new Color(242, 235, 220));
        DustType = DustID.BorealWood;
    }
}
