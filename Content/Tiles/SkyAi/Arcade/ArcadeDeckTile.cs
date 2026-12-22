using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadeDeckTile : ArcadeTile
{
    internal override Part Piece => Part.Deck;
    protected override Color Tint => new(81, 94, 126);
}
