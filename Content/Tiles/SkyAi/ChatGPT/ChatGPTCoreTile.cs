using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.ChatGPT;

public sealed class ChatGPTCoreTile : SkyAiCoreTile
{
    public override SkyAiKind Kind => SkyAiKind.ChatGPT;
    protected override Color Tint => new(244, 154, 175);
    protected override float Brightness => 0.9f;
}
