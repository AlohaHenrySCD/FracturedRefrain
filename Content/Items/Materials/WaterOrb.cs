using FracturedRefrain.Common.Items;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class WaterOrb : SkyAiOrb
{
    protected override Vector3 Glow => new(0.03f, 0.24f, 0.4f);
}
