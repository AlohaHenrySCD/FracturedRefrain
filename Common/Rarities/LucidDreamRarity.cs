using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Rarities;

/// <summary>
/// Exclusive rarity for Lucid Snapshot Case, smoothly cycling between peacock cyan,
/// Van Gogh warm gold, and starlight moon-white.
/// </summary>
public sealed class LucidDreamRarity : ModRarity
{
    private static readonly Color PeacockCyan = new(46, 214, 198);
    private static readonly Color VanGoghGold = new(255, 214, 110);
    private static readonly Color MoonWhite = new(238, 246, 255);

    public override Color RarityColor
    {
        get
        {
            float cycle = (Main.GlobalTimeWrappedHourly * 0.45f) % 3f;
            if (cycle < 0f)
            {
                cycle += 3f;
            }

            if (cycle < 1f)
            {
                float t = 0.5f - 0.5f * MathF.Cos(cycle * MathHelper.Pi);
                return Color.Lerp(PeacockCyan, VanGoghGold, t);
            }

            if (cycle < 2f)
            {
                float t = 0.5f - 0.5f * MathF.Cos((cycle - 1f) * MathHelper.Pi);
                return Color.Lerp(VanGoghGold, MoonWhite, t);
            }

            float t3 = 0.5f - 0.5f * MathF.Cos((cycle - 2f) * MathHelper.Pi);
            return Color.Lerp(MoonWhite, PeacockCyan, t3);
        }
    }

    public override int GetPrefixedRarity(int offset, float valueMult) => Type;
}
