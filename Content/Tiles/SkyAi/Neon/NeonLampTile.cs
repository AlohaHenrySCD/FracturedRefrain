using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.Neon;

public sealed class NeonLampTile : SkyAiLampTile
{
    public override SkyAiKind Kind => SkyAiKind.Neon;
    protected override Color Tint => new(32, 220, 236);
    protected override float Brightness => 0.65f;
}
