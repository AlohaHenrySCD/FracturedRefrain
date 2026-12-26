using FracturedRefrain.Common.CursedForest.Landscape;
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
            ? ModContent.GetInstance<ForestSpring>()
            : ModContent.GetInstance<ForestWater>();
}
