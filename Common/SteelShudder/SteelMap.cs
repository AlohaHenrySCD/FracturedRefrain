using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.SteelShudder;

internal static class SteelMap
{
    internal const byte Region = 4, Layout = 1;
    internal const int West = 1344, East = 2368, Current = 96, Coast = 1576, Quay = 2136, PierEnd = 2159;
    internal const int RailLeft = 1632, RailRight = 1816, Rail = 1020;
    internal const int WalkLeft = 1896, WalkRight = 2056, Walkway = 1008;
    internal static Point Pier => new(2150, Ground);
    internal static bool Land(int x) => x is >= Coast and < Quay;
    internal static bool Admits(Player player) => HarborSystem.HasSteel && !player.GetModPlayer<SteelPlayer>().SteelBanned;

    internal static int Surface(int x)
    {
        int distance = Math.Max(Coast - x, x - Quay + 1);
        if (distance <= 0)
            return Ground;
        if (distance < 48)
            return Ground + distance * 3 / 4;
        return Ground + 36 + (int)Math.Round(10 * (1 - Math.Cos((distance - 48) * Math.Tau / Current)));
    }

    internal static int StairX(int direction, int rise) =>
        direction > 0 ? WalkLeft - 1 + rise : WalkRight - rise;

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        for (int x = West; x < East; x++)
        {
            int top = Surface(x);
            for (int y = top; y < Floor; y++)
            {
                ushort material = y - top >= 16 ? TileID.Stone : !Land(x) ? TileID.Sandstone :
                    y == top ? TileID.MarbleBlock : TileID.GrayBrick;
                Main.tile[x, y].ResetToType(material);
            }
            if (x is >= Quay and < PierEnd)
            {
                Main.tile[x, Ground].ResetToType(TileID.MarbleBlock);
                if ((x - Quay) % 7 == 0)
                    for (int y = Ground + 1; y < top; y++)
                        Main.tile[x, y].ResetToType(TileID.GrayBrick);
            }
            if (x is >= RailLeft and < RailRight)
                Platform(x, Rail);
            if (x is >= WalkLeft and < WalkRight)
                Platform(x, Walkway);
        }
        foreach (int direction in new[] { 1, -1 })
            for (int rise = 1; rise <= Ground - Walkway; rise++)
                Platform(StairX(direction, rise), Ground - rise,
                    direction > 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft);
        SteelRooms.Generate();
    }

    private static void Platform(int x, int y, SlopeType slope = SlopeType.Solid)
    {
        Tile tile = Main.tile[x, y];
        tile.ResetToType(TileID.Platforms);
        tile.TileColor = PaintID.GrayPaint;
        tile.Slope = slope;
    }
}
