using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.DeepSeek;

public sealed class DeepSeekCoreTile : SkyAiCoreTile
{
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;
    protected override Color Tint => new(99, 242, 164);
    protected override float Brightness => 0.9f;
}
