using System;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Only the distant valley lives on the parallax layer. The near grove, foliage,
// lanterns and lodges are independently lit walls and tiles.
public sealed class ForestHorizon : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.Environment;
    public override bool IsSceneEffectActive(Player player) => ForestWorld.Active;
    public override ModSurfaceBackgroundStyle SurfaceBackgroundStyle =>
        Main.dedServ ? null : ModContent.GetInstance<EmberValley>();
}

public sealed class EmberValley : ModSurfaceBackgroundStyle
{
    public override void ModifyFarFades(float[] fades, float transitionSpeed)
    {
        for (int i = 0; i < fades.Length; i++)
            fades[i] = Math.Clamp(fades[i] + (i == Slot ? transitionSpeed : -transitionSpeed), 0f, 1f);
    }

    public override int ChooseCloseTexture(ref float scale, ref double parallax, ref float a, ref float b)
    {
        // The loader doubles scale, anchors a repeat at half the texture width
        // and scrolls it by cameraX * parallax. Pan within one continuous valley.
        const float scroll = .034f;
        float travel = Math.Max(0, Main.maxTilesX * 16 - Main.screenWidth);
        float width = Main.screenWidth + travel * scroll + 8;
        scale = Math.Max(.88f, Math.Max(width / 3072f, (Main.screenHeight + 760) / 2048f));
        float camera = Math.Max(1, Main.screenPosition.X);
        float center = (int)(3072 * scale) - Main.screenWidth * .5f;
        parallax = (center + (camera - travel * .5f) * scroll) / camera;
        a = 1100;
        b = 450 + .1f * (Main.screenHeight - 1080);
        return BackgroundTextureLoader.GetBackgroundSlot(Mod, "Common/CursedForest/Backgrounds/EmberValley");
    }
}
