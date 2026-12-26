using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.WaterStyles.StarSeaPort;

public sealed class StarSeaWaterStyle : ModWaterStyle
{
    public override int ChooseWaterfallStyle() => ModContent.GetInstance<StarSeaWaterfallStyle>().Slot;
    public override int GetSplashDust() => DustID.Water_Hallowed;
    public override int GetDropletGore() => GoreID.WaterDrip;
    public override Color BiomeHairColor() => new(81, 151, 225);

    public override void LightColorMultiplier(ref float r, ref float g, ref float b) =>
        (r, g, b) = (.88f, .94f, .99f);
}

public sealed class StarSeaWaterfallStyle : ModWaterfallStyle { }
