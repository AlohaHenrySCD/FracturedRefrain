using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.Neon;

public sealed class NeonBrickTile : SkyAiBrickTile
{
    public override SkyAiKind Kind => SkyAiKind.Neon;
    protected override Color Tint => new(66, 49, 114);
    protected override float Brightness => 0.08f;
}
