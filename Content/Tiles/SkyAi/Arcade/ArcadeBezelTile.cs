using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadeBezelTile : ArcadeTile
{
    internal override Part Piece => Part.Bezel;
    protected override Color Tint => new(35, 43, 71);
}
