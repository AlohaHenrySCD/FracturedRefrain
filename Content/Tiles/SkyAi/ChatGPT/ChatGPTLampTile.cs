using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Tiles.SkyAi.ChatGPT;

public sealed class ChatGPTLampTile : SkyAiLampTile
{
    public override SkyAiKind Kind => SkyAiKind.ChatGPT;
    protected override Color Tint => new(75, 197, 162);
    protected override float Brightness => 0.65f;
}
