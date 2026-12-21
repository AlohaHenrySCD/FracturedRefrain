using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.Claude;

public sealed class ClaudeLampTile : SkyAiLampTile
{
    public override SkyAiKind Kind => SkyAiKind.Claude;
    protected override Color Tint => new(236, 129, 84);
    protected override float Brightness => 0.65f;
}
