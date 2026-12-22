using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadeTrimTile : ArcadeTile
{
    internal override Part Piece => Part.Trim;
    protected override Color Tint => new(129, 224, 255);
    protected override float Brightness => 0.31f;
}
