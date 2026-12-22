using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.GlitchKing;

public sealed class GlitchBrickTile : GlitchStructureTile
{
    internal override Part Piece => Part.Brick;
    protected override Color Tint => new(91, 54, 127);
}
