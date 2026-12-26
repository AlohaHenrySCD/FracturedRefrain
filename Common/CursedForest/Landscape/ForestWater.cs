using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest.Landscape;

public sealed class ForestWater : ModWaterStyle
{
    public override int ChooseWaterfallStyle() => ModContent.GetInstance<ForestWaterfall>().Slot;
    public override int GetSplashDust() => DustID.Water_Corruption;
    public override int GetDropletGore() => GoreID.WaterDrip;
    public override Color BiomeHairColor() => new(139, 74, 203);
    public override void LightColorMultiplier(ref float r, ref float g, ref float b) =>
        (r, g, b) = (.95f, .87f, 1.02f);
}

public sealed class ForestSpring : ModWaterStyle
{
    public override int ChooseWaterfallStyle() => ModContent.GetInstance<ForestSpringfall>().Slot;
    public override int GetSplashDust() => DustID.Water_Hallowed;
    public override int GetDropletGore() => GoreID.WaterDrip;
    public override Color BiomeHairColor() => new(91, 228, 208);
    public override void LightColorMultiplier(ref float r, ref float g, ref float b) =>
        (r, g, b) = (.88f, .96f, .99f);
}

public sealed class ForestWaterfall : ModWaterfallStyle;
public sealed class ForestSpringfall : ModWaterfallStyle;
