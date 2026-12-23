using System;
using FracturedRefrain.Content.WaterStyles.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

[Autoload(Side = ModSide.Client)]
public sealed class CursedWaterScene : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
    public override ModWaterStyle WaterStyle => ModContent.GetInstance<CursedWaterStyle>();
    public override bool IsSceneEffectActive(Player player) =>
        Main.netMode != NetmodeID.Server && Grove.Active && Grove.Swamp(player) != 0;
}

internal static partial class Grove
{
    // The basin is bounded by the original waterline and floor, even after mining.
    internal static bool IsCursedWater(Point tile)
    {
        if (!Active || tile.Y < Water || !Forest(tile.X) || tile.Y >= Surface(tile.X))
            return false;
        Tile t = Main.tile[tile.X, tile.Y];
        if (t.LiquidType != LiquidID.Water || t.LiquidAmount == 0)
            return false;
        if (!Solid(t))
            return true;
        return t.IsHalfBlock ? WaterHeight(t) > 8 : t.BottomSlope || t.TopSlope && WaterHeight(t) > 1;
    }

    private static bool Solid(Tile tile) =>
        tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];

    internal static int WaterHeight(Tile t) => (t.LiquidAmount + 15) / 16;

    // Half-open vertical span of water at a pixel column, intersected with the open
    // part of a slope or half block. Platforms and actuated tiles don't hide water.
    internal static (int Top, int Bottom) WaterSpan(Tile tile, int u)
    {
        int top = 16 - WaterHeight(tile);
        if (!Solid(tile))
            return (top, 16);
        return tile.Slope switch
        {
            SlopeType.SlopeDownLeft => (top, u),
            SlopeType.SlopeDownRight => (top, 15 - u),
            SlopeType.SlopeUpLeft => (Math.Max(top, 16 - u), 16),
            SlopeType.SlopeUpRight => (Math.Max(top, u + 1), 16),
            _ => (top, tile.IsHalfBlock ? 8 : 0)
        };
    }

    internal static bool TouchesCursedWater(Player player)
    {
        if (!Active || Swamp(player) == 0)
            return false;
        Rectangle box = player.Hitbox;
        for (int x = box.Left / 16; x <= (box.Right - 1) / 16; x++)
        for (int y = Math.Max(Water, box.Top / 16); y <= (box.Bottom - 1) / 16; y++)
        {
            if (!IsCursedWater(new(x, y)))
                continue;
            for (int u = Math.Max(0, box.Left - x * 16); u < Math.Min(16, box.Right - x * 16); u++)
            {
                var (top, bottom) = WaterSpan(Main.tile[x, y], u);
                if (top < bottom && box.Bottom > y * 16 + top && box.Top < y * 16 + bottom)
                    return true;
            }
        }
        return false;
    }
}
