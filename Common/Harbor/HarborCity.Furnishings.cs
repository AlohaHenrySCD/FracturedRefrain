using System.Collections.Generic;
using FracturedRefrain.Content.Tiles.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborCity
{
    // The final storey, stair and threshold tiles must be in place before we test anchors.
    private readonly List<Fixture> street = new();
    private readonly record struct Fixture(int Type, Rectangle Area, Point? Torch = null);

    private void Stand<T>(int x, int floor = Ground, Point? torch = null) where T : HarborFurniture
    {
        int type = ModContent.TileType<T>();
        var data = TileObjectData.GetTileData(type, 0);
        street.Add(new(type, new(x - data.Width / 2, floor - data.Height, data.Width, data.Height), torch));
    }

    private void HangStar(int x, int top, int? torchY = null) =>
        Stand<HarborStarLanternTile>(x, top + 3, torchY.HasValue ? new Point(x, torchY.Value) : null);

    private void DressStreet(Dictionary<Point, Finish> original = null)
    {
        for (int id = 0; id < Count; id++)
        {
            var (x, floor) = Door(id);
            int side = id is 4 or 8 or 10 || id % 2 == 1 ? 1 : -1;
            Stand<HarborRosePotTile>(x + side * 6, floor);
            if (id is 0 or 2 or 3 or 5 or 6 or 7 or 12 or 13)
                Stand<HarborFlowerBoxTile>(x - side * 6, floor);
            if (id is 1 or 2 or 7 or 12)
                Stand<HarborFlowerBoxTile>(x + side * 11, floor - 12);
            if (id is 0 or 1 or 4 or 7 or 12)
                Stand<HarborTrailingVineTile>(x - side * 6, floor - 5);
        }

        foreach (var (left, right, floor, bays) in Galleries)
        for (int i = bays % 2; i < bays; i += 2)
        {
            int bay = i % 3 == 1 ? left + (right - left) * (i + 1) / bays - 3 :
                left + (right - left) * i / bays + 2;
            Stand<HarborFlowerBoxTile>(bay, floor + Tier);
        }
        foreach (var (x, floor, direction) in Flights)
            Stand<HarborRosePotTile>(x + 15 * direction, floor);
        foreach (int x in new[] { 2853, 2925, 2976, 3064, 3125, 3305, 3403, 3542, 3569, 3630, 3672 })
            Stand<HarborBenchTile>(x);
        Stand<HarborBenchTile>(2992, Ground - Tier);
        Stand<HarborBenchTile>(3254, Ground - Tier);
        Stand<HarborBenchTile>(3088, Ground - 3 * Tier);
        foreach (int x in new[] { 2856, 2922, 3061, 3128, 3302, 3533, 3577, 3633 })
            Stand<HarborFlowerBoxTile>(x);
        foreach (int x in new[] { 3527, 3608, 3652 })
            Stand<HarborLamppostTile>(x);
        foreach (int x in new[] { 3423, 3509, 3615, 3617, 3642, 3644 })
            Stand<HarborFreightTile>(x);
        foreach (int x in new[] { 3604, 3620, 3639, 3663, 3681 })
            Stand<HarborBollardTile>(x);

        foreach (var fixture in street)
            Install(fixture, original);
    }

    // Only the compact quay has these coordinates. Replay both wall layers so removing a
    // lamp restores the actual arch or tower beneath it. Never rebuild a room on load.
    internal static void RefreshFurnishings()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Dictionary<Point, Finish> original = new();
        new HarborCity(original, oldLamps: true).PaintCity(outsideOnly: true);
        HarborCity modern = new(new());
        modern.PaintCity(outsideOnly: true);
        modern.DressStreet(original);
    }

    private static bool Untouched(Tile t) =>
        !t.RedWire && !t.BlueWire && !t.GreenWire && !t.YellowWire && !t.HasActuator && !t.IsActuated &&
        !t.IsHalfBlock && t.Slope == SlopeType.Solid && t.LiquidAmount == 0 &&
        t.TileColor == PaintID.None && !t.IsTileFullbright && !t.IsTileInvisible && !t.IsWallInvisible;

    private void Install(Fixture fixture, Dictionary<Point, Finish> original)
    {
        var (type, area, torch) = fixture;
        var data = TileObjectData.GetTileData(type, 0);
        for (int id = 0; id < Count; id++)
            if (area.Intersects(HarborRoomGuard.Doorway(Door(id))))
                return;
        Rectangle check = area;
        if (original != null && torch is Point old)
        {
            // Later masonry may have concealed a lantern. Do not claim an unrelated torch.
            if (original.GetValueOrDefault(old) != Amber)
                return;
            check = Rectangle.Union(area, new Rectangle(old.X - 1, old.Y - 1, 3, 4));
        }

        for (int x = check.Left; x < check.Right; x++)
        for (int y = check.Top; y < check.Bottom; y++)
        {
            Point p = new(x, y);
            Tile t = Main.tile[x, y];
            if (!Untouched(t))
                return;
            if (original == null)
            {
                if (t.HasTile)
                    return;
                continue;
            }
            Finish wall = original.GetValueOrDefault(p);
            if (t.WallType != wall.Wall || t.WallColor != wall.Paint || t.IsWallFullbright != wall.Lit)
                return;
            if (p == torch)
            {
                if (!t.HasTile || t.TileType != TileID.Torches || t.TileFrameX != 0 || t.TileFrameY != 0)
                    return;
            }
            else if (t.HasTile)
                return;
        }

        if (data.AnchorBottom.tileCount > 0)
        {
            bool deck = area.Bottom == Ground && area.Left >= PierStart;
            bool platform = deck || area.Bottom < Ground;
            for (int x = area.Left; x < area.Right; x++)
            {
                Tile t = Main.tile[x, area.Bottom];
                if (!t.HasTile || !Untouched(t) || t.TileType != (platform ? TileID.Platforms : TileID.MarbleBlock) ||
                    platform && t.TileFrameY != (deck ? 0 : MarblePlatform))
                    return;
            }
        }

        // Only the intact old torch can occupy a destination cell. All wall-backed
        // replacements keep a full wall at every cell after the swap.
        if (!TileObject.CanPlace(area.Left + data.Origin.X, area.Top + data.Origin.Y, type, 0, -1,
            out var placement, checkStay: original != null && torch.HasValue))
            return;
        if (original != null && torch is Point flame)
        {
            Main.tile[flame.X, flame.Y].ClearTile();
            for (int x = check.Left; x < check.Right; x++)
            for (int y = check.Top; y < check.Bottom; y++)
            {
                Point p = new(x, y);
                Finish finish = wallPlan.GetValueOrDefault(p);
                if (finish == original.GetValueOrDefault(p))
                    continue;
                Tile t = Main.tile[x, y];
                t.WallType = finish.Wall;
                t.WallColor = finish.Paint;
                t.IsWallFullbright = finish.Lit;
                WorldGen.SquareWallFrame(x, y);
            }
        }
        TileObject.Place(placement);
    }
}
