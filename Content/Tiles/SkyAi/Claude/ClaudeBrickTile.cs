using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.Claude;

public sealed class ClaudeBrickTile : SkyAiBrickTile
{
    public override SkyAiKind Kind => SkyAiKind.Claude;
    protected override Color Tint => new(133, 61, 57);
    protected override float Brightness => 0.08f;
}
