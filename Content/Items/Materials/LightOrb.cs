using FracturedRefrain.Common.Items;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class LightOrb : SkyAiOrb
{
    protected override Vector3 Glow => new(0.4f, 0.34f, 0.18f);
}
