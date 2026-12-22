using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Walls.SkyAi.Arcade;

public sealed class ArcadeScreenWall : ArcadeWall
{
    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(19, 23, 44));
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector3 glow = Vector3.Lerp(Vector3.One, ArcadeTile.LightAt(i, j).ToVector3(), 0.28f) * 0.42f;
        r = System.Math.Max(r, glow.X);
        g = System.Math.Max(g, glow.Y);
        b = System.Math.Max(b, glow.Z);
    }
}
