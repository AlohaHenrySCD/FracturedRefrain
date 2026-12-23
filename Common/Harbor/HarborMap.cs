using System;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using FracturedRefrain.Common.Systems.SkyAi;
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
    internal const int WorldWidth = 8200;
    internal const int Sea = 1050, Ground = 1044;
    internal const int Left = 2820, Right = 3600, Ceiling = 610, Count = 14;
    internal const int PierStart = 3584, PierEnd = 3696;
    internal const int Loop = 160, UpperShore = Left - 64;
    private const int Offshore = 420, IslandRadius = 92;
    internal static readonly Point Arrival = new(UpperShore, Surface(UpperShore));
    internal static readonly Point ReturnGate = new(Left - 10, Ground + 1);
    internal static IHarborTravel Travel;
    internal static bool Active => Travel?.Active == true;

    // Beyond the two currents lie separate, real landfalls. Only a voyage changes the
    // player's permitted stretch of sea; swimming or teleporting never unlocks an island.
    internal static (int West, int East) Limits(int region) => region switch
    {
        1 => (800 - IslandRadius - Offshore, 800 + IslandRadius + Offshore),
        2 => (5600 - IslandRadius - Offshore, 5600 + IslandRadius + Offshore),
        SteelMap.Region => (SteelMap.West, SteelMap.East),
        Grove.Region => (Grove.West, Grove.East),
        _ => (Left - Offshore, Right + Offshore)
    };

    internal const int Floor = 1180;
    internal static int Regions => HarborSystem.HasSteel ? 5 : HarborSystem.HasGrove ? 4 : 3;
    internal static int Current(int region) => region switch
    {
        SteelMap.Region => SteelMap.Current,
        Grove.Region => Grove.Current,
        _ => Loop
    };
    internal static int FlightLimit(int region) => region switch { SteelMap.Region => int.MaxValue, Grove.Region => 30, _ => 100 };

    internal static bool InTide(Vector2 position) =>
        InRegion(position) && !Grove.Forest(position.ToTileCoordinates().X) && !SteelMap.Land(position.ToTileCoordinates().X);

    internal static bool InRegion(Vector2 worldPosition)
    {
        Point p = worldPosition.ToTileCoordinates();
        if (!Active || p.Y < Ceiling || p.Y >= Floor)
            return false;
        for (int region = 0; region < Regions; region++)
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
        Grove.Region => Grove.Pier,
        SteelMap.Region => SteelMap.Pier,
        _ => HarborCity.Berth
    };

    internal static int Surface(int x)
    {
        const int shelf = 116, shelfDepth = 19, deepest = 64;
        if (HarborSystem.CompactQuay && x >= PierStart && x < Right + shelf)
        {
            // Drop below the quay, then rise gently to meet the first repeating wave.
            int depth = Math.Min(24, 15 + (x - PierStart) / 7);
            return Sea + Math.Min(depth, shelfDepth + (Right + shelf - x) / 7);
        }

        if (x is >= SteelMap.West and < SteelMap.East)
            return SteelMap.Surface(x);
        if (Grove.InRegion(x))
            return Grove.Surface(x);
        int distance = x < Left - Offshore ? Math.Abs(x - 800) - IslandRadius :
            x >= Right + Offshore ? Math.Abs(x - 5600) - IslandRadius : Math.Max(Left - x, x - Right);
        if (distance <= 0)
            return Ground;
        if (distance <= 96)
            return Ground + distance / 8;

        // Swimmers wrap from 340 to 180 tiles offshore. Match the seabed a
        // full 64 tiles on either side of the landing, including the camera edges.
        if (distance < shelf)
        {
            double t = (distance - 96.0) / (shelf - 96);
            return Sea + 6 + (int)Math.Round((shelfDepth - 6) * t * t * (3 - 2 * t));
        }
        double wave = Math.Tau * ((distance - shelf) % Loop) / Loop;
        return Sea + shelfDepth + (int)Math.Round((deepest - shelfDepth) * (0.5 - 0.5 * Math.Cos(wave)));
    }

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        HarborSystem.ResetWorld(generating: true);
        Main.spawnTileX = Arrival.X;
        Main.spawnTileY = Arrival.Y;
        for (int region = 0; region <= 2; region++)
        {
            var (west, east) = Limits(region);
            BuildCoast(west, east);
        }
        HarborCity.Generate();
        Grove.Generate();
        SteelMap.Generate();
        HarborSystem.MarkGenerated(SkyAiWorldSystem.BuildHarborArcade());
    }

    private static void BuildCoast(int west, int east)
    {
        for (int x = west; x < east; x++)
        {
            int top = Surface(x);
            bool quay = x >= Left && top == Ground && x <= Right;
            bool glacier = x >= Right + Offshore;
            ushort shore = quay ? TileID.MarbleBlock : glacier ? TileID.SnowBlock : TileID.Sand;
            for (int y = top; y < Floor; y++)
            {
                int depth = y - top;
                ushort material = depth < 9 ? shore : depth < 28 ? TileID.Sandstone : TileID.Stone;
                if (glacier && depth is >= 9 and < 38)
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
