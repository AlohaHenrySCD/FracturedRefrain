using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.GlitchKing;

public sealed class GlitchAltarTile : GlitchStructureTile
{
    internal override Part Piece => Part.Core;
    protected override Color Tint => new(249, 83, 199);
    protected override float Brightness => 0.88f;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style3x3);
        data.Width = 5;
        data.Origin = new Point16(2, 2);
        data.AnchorBottom = new AnchorData(data.AnchorBottom.type, 5, 0);
        data.CoordinateHeights = [16, 16, 16];
        data.LavaDeath = false;
        TileObjectData.addTile(Type);
    }

    public override bool RightClick(int i, int j) => GlitchAltarSystem.Interact(i, j);
}
