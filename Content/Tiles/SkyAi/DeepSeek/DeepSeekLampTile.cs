using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.DeepSeek;

public sealed class DeepSeekLampTile : SkyAiLampTile
{
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;
    protected override Color Tint => new(64, 159, 249);
    protected override float Brightness => 0.65f;
}
