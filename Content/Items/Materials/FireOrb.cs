using FracturedRefrain.Common.Items;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class FireOrb : SkyAiOrb
{
    protected override Vector3 Glow => new(0.4f, 0.13f, 0.03f);
}
