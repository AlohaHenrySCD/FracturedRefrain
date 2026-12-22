using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadeButtonTile : ArcadeTile
{
    internal override Part Piece => Part.Button;
    protected override Color Tint => new(255, 147, 105);
    protected override float Brightness => 0.25f;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style2x2);
        data.CoordinateWidth = 16;
        data.CoordinateHeights = [16, 16];
        data.CoordinatePadding = 2;
        data.LavaDeath = false;
        TileObjectData.addTile(Type);
    }
}
