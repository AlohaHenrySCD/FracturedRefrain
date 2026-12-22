using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadeSpeakerTile : ArcadeTile
{
    internal override Part Piece => Part.Speaker;
    protected override Color Tint => new(54, 63, 89);
}
