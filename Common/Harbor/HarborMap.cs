using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Harbor;

// Keep the optional dependency out of all eagerly loaded types.
internal interface IHarborTravel
{
    bool Active { get; }
    void Enter(int player);
    void Exit();
}

internal static class HarborMap
{
    internal const int Sea = 1050, Ground = 1044;
    internal const int Left = 2820, Right = 3600, Ceiling = 610, Count = 14;
    internal const int Loop = 320, UpperShore = Left - 64;
    internal static readonly Point ReturnGate = new(Left - 10, Ground + 1);
    internal static IHarborTravel Travel;
    internal static bool Active => Travel?.Active == true;
    internal static bool CanEnter(Player player) => Travel != null && ShatteredFirmamentSystem.InMainWorld &&
        ShatteredFirmamentSystem.FirmamentShattered && player.position.Y <= 128 * 16f;

    // Beyond the two currents lie separate, real landfalls. Only a voyage changes the
    // player's permitted stretch of sea; swimming or teleporting never unlocks an island.
    internal static (int West, int East) Limits(int region) => region switch
    {
        1 => (250, 1350),
        2 => (5050, 6150),
        _ => (2070, 4350)
    };

    internal const int Floor = 1500;
    internal static bool InTide(Vector2 worldPosition)
    {
        Point p = worldPosition.ToTileCoordinates();
        if (!Active || p.Y < Ceiling || p.Y >= Floor)
            return false;
        for (int region = 0; region <= 2; region++)
        {
            var (west, east) = Limits(region);
            if (p.X >= west && p.X < east)
                return true;
        }
        return false;
    }

    internal static Point Landing(int region) => region switch
    {
        1 => new(884, Ground),
        2 => new(5684, Ground),
        _ => HarborCity.Berth
    };

    internal static int Surface(int x)
    {
        int distance = x < 1540 ? Math.Abs(x - 800) - 92 :
            x > 4860 ? Math.Abs(x - 5600) - 92 : Math.Max(Left - x, x - Right);
        if (distance <= 0)
            return Ground;
        if (distance <= 96)
            return Ground + distance / 8;
        double depth = Math.Min(distance - 96, 490) * 0.76;
        return Ground + 12 + (int)(depth * (1 + 0.07 * Math.Sin(x * 0.04) + 0.04 * Math.Sin(x * 0.13)));
    }

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Main.spawnTileX = UpperShore;
        Main.spawnTileY = Surface(UpperShore);
        for (int region = 0; region <= 2; region++)
        {
            var (west, east) = Limits(region);
            BuildCoast(west, east);
        }
        HarborCity.Generate();
        HarborSystem.MarkGenerated();
    }

    private static void BuildCoast(int west, int east)
    {
        for (int x = west; x < east; x++)
        {
            int top = Surface(x);
            bool pier = x >= Left && x <= Right;
            ushort shore = pier ? TileID.MarbleBlock : x > 4860 ? TileID.SnowBlock : TileID.Sand;
            for (int y = top; y < Floor; y++)
            {
                int depth = y - top;
                ushort material = depth < 9 ? shore : depth < 28 ? TileID.Sandstone : TileID.Stone;
                if (x > 4860 && depth is >= 9 and < 38)
                    material = TileID.IceBlock;
                Main.tile[x, y].ResetToType(material);
            }
        }
    }

    internal static void BuildLandfalls()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        // Clay-coloured watch ruins and a glacier of prismatic ridges give each
        // anchorage its own silhouette, mineable materials and paths above the shore.
        for (int dx = -78; dx <= 58; dx++)
        {
            int h = 14 + (int)(8 * Math.Sin(dx * .17) + 6 * Math.Cos(dx * .31));
            for (int j = 1; j <= h; j++)
            {
                Main.tile[5600 + dx, Ground - j].ResetToType(j == h ? TileID.SnowBlock :
                    (dx + 100) % 19 < 3 ? TileID.BreakableIce : TileID.IceBlock);
                if (j <= h / 2)
                    Main.tile[800 + dx, Ground - j].ResetToType(TileID.Sandstone);
            }
            int span = (dx + 78) % 22;
            int height = dx < -35 ? 30 : dx < 30 ? 22 : 16;
            for (int j = 1; j <= height; j++)
            {
                if (span <= 2 || j >= height - 2 || Math.Abs(span - 12) + j > height + 3)
                    Main.tile[800 + dx, Ground - j].WallType = WallID.SandstoneBrick;
            }
            if (span > 0)
                Main.tile[800 + dx, Ground - height].ResetToType(TileID.Platforms);
        }
    }
}
