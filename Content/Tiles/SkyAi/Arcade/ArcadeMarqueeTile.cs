using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Content.Tiles.SkyAi.Arcade;

public sealed class ArcadeMarqueeTile : ArcadeTile
{
    internal override Part Piece => Part.Marquee;
    protected override Color Tint => new(196, 161, 255);
    protected override float Brightness => 0.68f;
}
