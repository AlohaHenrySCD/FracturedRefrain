using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.DeepSeek;

public sealed class DeepSeekBrickTile : SkyAiBrickTile
{
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;
    protected override Color Tint => new(33, 70, 142);
    protected override float Brightness => 0.08f;
}
