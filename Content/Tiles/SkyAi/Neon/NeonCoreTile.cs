using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.Neon;

public sealed class NeonCoreTile : SkyAiCoreTile
{
    public override SkyAiKind Kind => SkyAiKind.Neon;
    protected override Color Tint => new(255, 76, 172);
    protected override float Brightness => 0.9f;
}
