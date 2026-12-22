using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Walls.SkyAi.Arcade;

public sealed class ArcadeCasingWall : ArcadeWall
{
    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(14, 17, 31));
    }
}
