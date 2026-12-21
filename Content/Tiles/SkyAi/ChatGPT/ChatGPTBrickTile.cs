using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.ChatGPT;

public sealed class ChatGPTBrickTile : SkyAiBrickTile
{
    public override SkyAiKind Kind => SkyAiKind.ChatGPT;
    protected override Color Tint => new(35, 97, 93);
    protected override float Brightness => 0.08f;
}
