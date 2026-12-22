using System;
using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Walls.SkyAi.GlitchKing;

public sealed class GlitchScreenWall : ArcadeWall
{
    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(27, 19, 49));
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        r = Math.Max(r, 0.38f);
        g = Math.Max(g, 0.36f);
        b = Math.Max(b, 0.42f);
    }
}
