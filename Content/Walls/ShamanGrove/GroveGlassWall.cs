using FracturedRefrain.Common.ShamanGrove;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Walls.ShamanGrove;

public sealed class GroveGlassWall() : GroveWall(WallID.Glass, new(74, 153, 156), translucent: true)
{
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode != NetmodeID.Server)
            (r, g, b) = (.23f, .43f, .48f);
    }
}
