using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private const int Heart = (Root + Mask) / 2;
    private static ushort Bark => (ushort)ModContent.TileType<ForestBark>();
    private static ushort Heartwood => (ushort)ModContent.WallType<ForestHeartwood>();

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.maxTilesX != Width || Main.maxTilesY != Height)
            return;

        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
                Main.tile[x, y].ClearEverything();
            Soil(x);
        }

        // The low, far trunks use real walls. Branches in reach use real blocks.
        for (int x = 75; x < Width - 60; x += 43 + x % 31)
            Grove(x);

        Gate(West, 8);
        Gate(East, 6);
        RootChamber();
        Climb();
        Walkway();
        Hamlet();
        Marsh();

        // Keep the deep solid fill out of the framing pass.
        for (int x = 6; x < Width - 6; x++)
            for (int y = Sky - 40; y < PoolBottom + 28; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile)
                    WorldGen.TileFrame(x, y, resetFrame: true);
                if (t.WallType != WallID.None)
                    Framing.WallFrame(x, y, resetFrame: true);
            }
        ApplyState();
    }

    // Only the authority builds the world. Clients mirror the two synchronized
    // state bits on loaded tiles. New sections include the native actuation bits.
    internal static void ApplyState()
    {
        bool fight = ForestWorld.Fighting, open = ForestWorld.Resolved;
        // WorldGen.IsRope ignores actuation. This vine exists only in the hollow.
        Main.tileRope[ModContent.TileType<ForestVine>()] = !fight;
        for (int x = West - 80; x <= East + 80; x++)
            for (int y = Sky - 40; y < Floor; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType is TileID.Grass or TileID.Dirt)
                    continue;
                if (x > TunnelLeft && x < TunnelRight && y == WaterLine - 1)
                {
                    // A sunken bridge rises once the curse breaks.
                    t.IsActuated = t.IsTileInvisible = !open;
                    continue;
                }
                bool gate = (Math.Abs(x - West) <= 8 || Math.Abs(x - East) <= 6)
                    && y >= Floor - 12 && t.TileType == Bark;
                t.IsActuated = fight || (open && gate);
            }

        for (int x = East - 6; x <= East + 6; x++)
            for (int y = WaterLine; y <= WaterLine + 4; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile && t.TileType == Bark)
                    t.IsActuated = fight || open;
            }
        SetSpringWater(!fight);
    }

    private static int Surface(int x)
    {
        if (x >= TunnelLeft && x <= TunnelRight)
            return Math.Min(PoolBottom, WaterLine + Math.Min(x - TunnelLeft, TunnelRight - x));
        // Keep the spawn, both tree entrances, the mask and the dry return route level.
        foreach (int pool in Pools)
        {
            int depth = 14 - Math.Abs(x - pool);
            if (depth > 0)
                return Floor + Math.Min(4, depth);
        }
        foreach (int ridge in Ridges)
        {
            int height = (15 - Math.Abs(x - ridge)) / 4;
            if (height > 0)
                return Floor - height;
        }
        return Floor;
    }

    private static readonly int[] Pools = [493, 690, 935, 1035, 1122, 1284];
    private static readonly int[] Ridges = [457, 531, 650, 732, 900, 985, 1076, 1152, 1255, 1320];

    private static void Soil(int x)
    {
        int ground = Surface(x);
        for (int y = ground; y < Height; y++)
        {
            int depth = y - ground;
            Tile t = Main.tile[x, y];
            t.HasTile = true;
            t.TileType = depth == 0 ? TileID.Grass : depth > 13 + (int)(Math.Sin(x * .17) * 4) ? TileID.Stone : TileID.Dirt;
            if (depth == 0)
                t.TileColor = ground > Floor ? PaintID.PurplePaint : x % 17 < 6 ? PaintID.RedPaint : PaintID.OrangePaint;
        }
        for (int y = WaterLine; y < ground; y++)
            Water(x, y);

        if (x > TunnelLeft && x < TunnelRight && ground < PoolBottom)
        {
            Tile bank = Main.tile[x, ground];
            bank.Slope = x < East ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight;
        }
    }

    private static void Marsh()
    {
        for (int x = TunnelLeft + 1; x < TunnelRight; x++)
        {
            Block(x, WaterLine - 1, TileID.Platforms);
            for (int y = WaterLine + 2; y < Surface(x); y++)
                Wall(x, y, Heartwood, PaintID.PurplePaint);
        }
        foreach (int center in Pools)
        {
            foreach (int offset in new[] { -12, -8, 8, 12 })
            {
                var reed = WorldGen.PlaceCatTail(center + offset, WaterLine);
                if (reed.X >= 0)
                    for (int i = 0; i < 5; i++)
                        WorldGen.GrowCatTail(reed.X, reed.Y);
            }
            foreach (int offset in new[] { -7, 2, 7 })
                WorldGen.PlaceLilyPad(center + offset, WaterLine);
            for (int dx = -10; dx <= 10; dx += 5)
            {
                int x = center + dx;
                for (int y = Floor; y < Surface(x); y++)
                    Wall(x, y, Heartwood);
                for (int w = -1; w <= 1; w++)
                    Block(x + w, Floor - 1, TileID.Platforms, PaintID.BrownPaint);
            }
        }
        foreach (int x in new[] { TunnelLeft - 3, TunnelRight + 3, Shore - 6, Shore + 6 })
            Post(x, Floor, 5);
    }

    private static Tile Block(int x, int y, ushort type, byte paint = PaintID.None)
    {
        Tile t = Main.tile[x, y];
        t.HasTile = true;
        t.TileType = type;
        t.TileColor = paint;
        t.TileFrameX = t.TileFrameY = 0;
        return t;
    }

    private static void Wall(int x, int y, ushort type, byte paint = PaintID.None)
    {
        Tile t = Main.tile[x, y];
        t.WallType = type;
        t.WallColor = paint;
    }

    private static void Water(int x, int y)
    {
        Tile t = Main.tile[x, y];
        t.LiquidType = LiquidID.Water;
        t.LiquidAmount = byte.MaxValue;
    }
}
