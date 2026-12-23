using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Systems;

internal enum JugResult : byte { Success, Blocked, NeedShimmer, NeedBasin, Interrupted }

internal static class SilverJugPool
{
    private const int Range = 96;

    // Only the authority reads tiles. Keep the clicked column in the pool, preferring its middle.
    internal static JugResult Transfer(Player player, Point at, bool pour)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !WorldGen.InWorld(at.X, at.Y, 10) || !Reachable(player, at.X, at.Y))
            return JugResult.Blocked;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            int x = at.X + (attempt == 0 ? 0 : attempt == 1 ? -1 : 1), y = at.Y;
            if (!Matches(x, y, pour))
                continue;
            if (!Reachable(player, x, y))
                return JugResult.Blocked;

            // Validate the complete reservoir before touching any cell. The next request sees
            // either the original pool or the final one, even when both players click together.
            int rows = 2;
            for (int i = x - 1; i <= x + 1; i++)
            {
                int remaining = 2 * byte.MaxValue;
                for (int j = y; j <= y + 2 && remaining > 0; j++)
                {
                    Tile t = Main.tile[i, j];
                    int units = pour ? byte.MaxValue : System.Math.Min(remaining, t.LiquidAmount);
                    t.LiquidAmount = pour ? byte.MaxValue : (byte)(t.LiquidAmount - units);
                    t.LiquidType = t.LiquidAmount == 0 ? LiquidID.Water : LiquidID.Shimmer;
                    remaining -= units;
                    if (j == y + 2)
                        rows = 3;
                }
            }

            for (int i = x - 2; i <= x + 2; i++)
            for (int j = y - 1; j <= y + rows; j++)
                if (Main.tile[i, j].LiquidAmount > 0)
                    Liquid.AddWater(i, j);

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendTileSquare(-1, x - 1, y, 3, rows);
            return JugResult.Success;
        }
        return pour ? JugResult.NeedBasin : JugResult.NeedShimmer;
    }

    private static bool Reachable(Player player, int x, int y)
    {
        Vector2 opening = new(x * 16 + 8, y * 16 - 8);
        return Vector2.DistanceSquared(player.Center, opening) <= Range * Range &&
            Collision.CanHitLine(player.Center, 1, 1, opening, 1, 1);
    }

    private static bool Matches(int x, int y, bool pour)
    {
        for (int i = x - 1; i <= x + 1; i++)
        {
            Tile above = Main.tile[i, y - 1];
            if (above.LiquidAmount != 0 || WorldGen.SolidOrSlopedTile(above))
                return false;
            if (pour && !WorldGen.SolidTile(i, y + 2))
                return false;
            // A natural pool can have a partially filled surface. Draw the balance from
            // the same column below, never through an air gap, a block or another liquid.
            int remaining = 2 * byte.MaxValue;
            for (int j = y; j <= y + 2 && remaining > 0; j++)
            {
                Tile t = Main.tile[i, j];
                if (t.HasTile && !TileID.Sets.Platforms[t.TileType])
                    return false;
                if (pour ? t.LiquidAmount != 0 : t.LiquidAmount == 0 || t.LiquidType != LiquidID.Shimmer)
                    return false;
                remaining -= pour ? byte.MaxValue : t.LiquidAmount;
            }
            if (remaining > 0)
                return false;
        }
        return !pour || WorldGen.SolidTile(x - 2, y) && WorldGen.SolidTile(x + 2, y) &&
            WorldGen.SolidTile(x - 2, y + 1) && WorldGen.SolidTile(x + 2, y + 1);
    }
}
