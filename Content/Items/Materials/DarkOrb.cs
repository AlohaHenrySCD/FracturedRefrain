using FracturedRefrain.Common.Items;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class DarkOrb : SkyAiOrb
{
    protected override Vector3 Glow => new(0.25f, 0.05f, 0.36f);
}
