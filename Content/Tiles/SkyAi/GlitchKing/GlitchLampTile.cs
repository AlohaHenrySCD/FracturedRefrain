using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.GlitchKing;

public sealed class GlitchLampTile : GlitchStructureTile
{
    internal override Part Piece => Part.Lamp;
    protected override Color Tint => new(79, 246, 255);
    protected override float Brightness => 1.1f;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style2x2);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorWall = true;
        data.CoordinateHeights = [16, 16];
        data.LavaDeath = false;
        TileObjectData.addTile(Type);
    }
}
