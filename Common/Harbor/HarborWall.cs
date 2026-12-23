using FracturedRefrain.Content.Walls.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

public abstract class HarborWall(ushort original, int drop, int dust, Color color) : ModWall
{
    internal ushort Original => original;
    internal Color MapColor => color;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = true;
        VanillaFallbackOnModDeletion = original;
        RegisterItemDrop(drop);
        DustType = dust;
        AddMapEntry(color, CreateMapEntryName());
    }

    // The three variations form one continuous diagonal reflection. Keep the
    // engine's edge masks, including all five interior styles, even after repairs.
    public override bool WallFrame(int i, int j, bool randomizeFrame, ref int style, ref int frameNumber)
    {
        frameNumber = (i + j) % 3;
        return true;
    }
}

public abstract class HarborGlass(ushort original, int drop, Color color, Vector3 light)
    : HarborWall(original, drop, DustID.Glass, color)
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        // Adjacent panes share a leading strip around the outside only.
        Main.wallBlend[Type] = ModContent.WallType<StarlightOpalWall>();
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        (r, g, b) = (light.X, light.Y, light.Z);
    }
}
