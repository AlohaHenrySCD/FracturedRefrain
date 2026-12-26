using FracturedRefrain.Content.WaterStyles.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

[Autoload(Side = ModSide.Client)]
public sealed class ForestLight : ModSystem
{
    // A client can leave the server during battle, before the restoration packet.
    public override void OnWorldUnload() => Main.tileRope[ModContent.TileType<ForestVine>()] = true;

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!ForestWorld.Active)
            return;
        if (ForestWorld.Fighting)
            (tileColor, backgroundColor) = (new Color(105, 89, 130), new Color(48, 36, 74));
        else if (ForestWorld.Cursed)
            (tileColor, backgroundColor) = (new Color(189, 152, 178), new Color(109, 79, 132));
        else
            (tileColor, backgroundColor) = (new Color(242, 204, 162), new Color(227, 164, 114));
    }
}

public sealed class ForestWaterScene : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsSceneEffectActive(Player player) => ForestWorld.Active;

    public override ModWaterStyle WaterStyle => Main.dedServ ? null :
        ForestWorld.Resolved || Main.LocalPlayer.Center.Y < (Floor + Canopy) * 8
            ? ModContent.GetInstance<StarSeaWaterStyle>()
            : ModContent.GetInstance<ForestWater>();
}

public sealed class ForestWater : ModWaterStyle
{
    public override string Texture => $"Terraria/Images/Misc/water_{WaterStyleID.Corrupt}";
    public override string BlockTexture => $"Terraria/Images/Liquid_{WaterStyleID.Corrupt}";
    public override string SlopeTexture => $"Terraria/Images/LiquidSlope_{WaterStyleID.Corrupt}";
    public override int ChooseWaterfallStyle() => 3;
    public override int GetSplashDust() => DustID.Water_Corruption;
    public override int GetDropletGore() => GoreID.WaterDrip;
    public override Color BiomeHairColor() => new(139, 74, 203);
    public override void LightColorMultiplier(ref float r, ref float g, ref float b) =>
        (r, g, b) = (.95f, .87f, 1.02f);
}
