using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// Keep the shared surface fade used by the firmament and boss skies.
// The photograph no longer registers or takes over a sky.
internal static class LucidDreamcoreSkySystem
{
    internal static bool HasSkyPriority => false;
    internal static bool OwnsSky(Player player) => false;

    internal static float SurfaceLight(Player player)
    {
        float depth = player.Center.Y / 16f - (float)Main.worldSurface;
        return MathHelper.SmoothStep(1f, 0f, (depth - 8f) / 36f);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class LucidDreamcoreBackgroundStyle : ModSurfaceBackgroundStyle
{
    public override void ModifyFarFades(float[] fades, float transitionSpeed)
    {
        for (int i = 0; i < fades.Length; i++)
            fades[i] = Math.Clamp(fades[i] + (i == Slot ? transitionSpeed : -transitionSpeed), 0f, 1f);
    }

    public override bool PreDrawCloseBackground(SpriteBatch spriteBatch) => false;
}
