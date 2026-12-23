using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.WaterStyles.ShamanGrove;

public sealed class CursedWaterStyle : ModWaterStyle
{
    public override int ChooseWaterfallStyle() => ModContent.GetInstance<CursedWaterfallStyle>().Slot;
    public override int GetSplashDust() => DustID.Water_Corruption;
    public override int GetDropletGore() => GoreID.WaterDrip;
    public override Color BiomeHairColor() => new(92, 210, 157);

    public override void LightColorMultiplier(ref float r, ref float g, ref float b) =>
        (r, g, b) = (.89f, .82f, .98f);
}

public sealed class CursedWaterfallStyle : ModWaterfallStyle { }
