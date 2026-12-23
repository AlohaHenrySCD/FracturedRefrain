using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Systems;

internal static class ShimmerShore
{
    internal const int Range = 96;

    internal static bool TryFind(Player player, out Point shore)
    {
        Point center = player.Center.ToTileCoordinates();
        shore = default;
        float closest = Range * Range;
        for (int y = center.Y - Range / 16; y <= center.Y + Range / 16; y++)
        for (int x = center.X - Range / 16; x <= center.X + Range / 16; x++)
        {
            if (!WorldGen.InWorld(x, y, 2))
                continue;
            Tile tile = Main.tile[x, y];
            if (tile.LiquidType != LiquidID.Shimmer || tile.LiquidAmount < 32 ||
                Main.tile[x, y - 1].LiquidAmount > 0 || WorldGen.SolidTile(x, y) || WorldGen.SolidTile(x, y - 1))
                continue;
            Vector2 at = new(x * 16 + 8, y * 16 + 8);
            float distance = Vector2.DistanceSquared(at, player.Center);
            if (distance > closest || !Collision.CanHitLine(player.Center, 1, 1, at - Vector2.UnitY * 9, 1, 1))
                continue;
            closest = distance;
            shore = new Point(x, y);
        }
        return shore != default;
    }
}
