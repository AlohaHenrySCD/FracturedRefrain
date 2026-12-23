using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Tiles.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

internal static class GrovePropTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    private static (int Width, int Height) Size(string name)
    {
        var png = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Grove", name + ".png"));
        Check(png[25] == 6, $"RGBA {name}");
        return (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
    }

    // Exercise each shoreline on a clean in-memory fixture. Real saves
    // never call the generator on load, regardless of their layout version.
    internal static void Regenerate()
    {
        WorldGen.gen = true;
        for (int x = Grove.West; x < Grove.East; x++)
        for (int y = 880; y < HarborMap.Floor; y++)
            Main.tile[x, y].ClearEverything();
        for (int id = HarborMap.Count; id <= Grove.Secret; id++)
        {
            var room = Grove.Interior(id);
            for (int x = room.Left; x < room.Right; x++)
            for (int y = room.Top; y < room.Bottom; y++)
                Main.tile[x, y].ClearEverything();
        }
        Grove.Generate();
        WorldGen.gen = false;
    }

    // Jump between the facing tips of successive runs with the SDK collision
    // routine. No wing thrust, hooks or immunity to water in either direction.
    private static void Jump(Point from, Point to)
    {
        Vector2 start = from.ToWorldCoordinates(8, 0), end = to.ToWorldCoordinates(8, 0);
        Vector2 pos = start - new Vector2(10, 42);
        float speed = -6;
        for (int tick = 0; tick < 40; tick++)
        {
            var move = Collision.TileCollision(pos, new(Math.Clamp(end.X - pos.X - 10, -5, 5), speed), 20, 42);
            pos += move;
            Check(pos.Y + 42 < Grove.Water * 16, $"Wet jump {from} to {to}");
            if (speed > 0 && move.Y != speed)
                break;
            speed += .4f;
        }
        Check(pos + new Vector2(10, 42) == end, $"Jump {from} to {to} ended at {pos}");
    }

    private static void Crossings()
    {
        foreach (int side in new[] { -1, 1 })
        {
            int from = side < 0 ? Grove.ShoreLeft : Grove.Center + Grove.Radius + 1;
            int until = side < 0 ? Grove.Center - Grove.Radius : Grove.ShoreRight;
            var props = new Dictionary<ushort, int>();
            for (int x = from; x < until; x++)
            {
                int y = Grove.Surface(x);
                Check(Math.Abs(y - Grove.Surface(x - 1)) <= 1, $"Abrupt bank at {x}");
                Tile t = Main.tile[x, y - 1];
                if (t.HasTile && !Main.tileSolid[t.TileType] && TileObjectData.TopLeft(x, y - 1).X == x)
                    props[t.TileType] = props.GetValueOrDefault(t.TileType) + 1;
            }
            int Count<T>() where T : ModTile => props.GetValueOrDefault((ushort)ModContent.TileType<T>());
            Check(Count<GroveTotemTile>() is >= 2 and <= 3 && Count<GroveReedsTile>() >= 8 &&
                Count<GroveFungusTile>() > 0 && Count<GroveHerbsTile>() > 0 && Count<GroveStumpTile>() > 0,
                $"Marsh props on side {side}: {string.Join(", ", props.Select(p => TileLoader.GetTile(p.Key).Name + "=" + p.Value))}");
            Check(Grove.Pools.Count(p => p.Left >= from && p.Right < until) == 5, "Five pools per shore");
        }
        int jumps = 0;
        foreach (var (left, right, depth) in Grove.Pools)
        {
            Point last = new(left, HarborMap.Ground);
            int run = 0;
            for (int x = left + 1; x <= right; x++)
            {
                int y = HarborMap.Ground - 1;
                while (y < Grove.Water && !WorldGen.SolidOrSlopedTile(x, y) &&
                    !(Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<GrovePlatformTile>()))
                    y++;
                if (x < right && (y == Grove.Water || Main.tile[x, y].TileType != ModContent.TileType<GrovePlatformTile>()))
                    continue;
                Point next = new(x, y);
                if (x > last.X + 1)
                {
                    Check(last.X == left || run is >= 3 and <= 6, $"Short or continuous crossing at {last}");
                    Jump(last, next);
                    Jump(next, last);
                    jumps += 2;
                    run = 0;
                }
                else
                    Check(y == last.Y, "Level footing");
                run++;
                last = next;
            }
            Check(last.X == right && Grove.Surface((left + right) / 2) == Grove.Water + depth, "Basin depth");
        }
        Console.WriteLine($"PASS  Ten broken crossings, {jumps} dry jumps, gentle banks and five marsh props per shore");
    }

    internal static void Run()
    {
        var walls = HarborFixtures.GroveWalls;
        var tiles = HarborFixtures.GroveTiles;
        var count = new Dictionary<ushort, int>();
        var seen = new HashSet<ushort>();
        var stations = new HashSet<ushort>();
        var wallGuard = new GroveWallGuard();
        var guard = new GroveGuard();
        Check(walls.Count == 6 && tiles.Count == 16, "Grove materials");
        foreach (var (type, item) in walls)
        {
            int drop = 0;
            Check(item.Item.createWall == type && Main.wallHouse[type] && item.Item.value > 0 &&
                WallLoader.Drop(1, 1, type, ref drop) && drop == item.Type &&
                Size(WallLoader.GetWall(type).Name) == (468, 180), $"Wall {item.Name}");
        }
        foreach (var (type, item) in tiles)
        {
            Check(item.Item.createTile == type && item.Item.value > 0 &&
                TileLoader.GetItemDropFromTypeAndStyle(type) == item.Type, $"Drop {item.Name}");
            var tile = TileLoader.GetTile(type);
            var data = TileObjectData.GetTileData(type, 0);
            var expected = tile is GroveRoadTile ? (288, 270) :
                (data.Width * 18 * data.StyleMultiplier, data.Height * 18);
            Check(Size(tile.Name) == expected, $"Sheet {tile.Name} expected {expected}");
        }
        foreach (var item in walls.Values.Concat(tiles.Values))
            Check(Size(item.Name) is (> 0, > 0), $"Icon {item.Name}");
        foreach (var lang in new[] { "zh-Hans", "en-US" })
        {
            var items = Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.Items.hjson");
            var names = Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.Walls.hjson");
            foreach (var item in walls.Values.Concat(tiles.Values))
                Check(!string.IsNullOrWhiteSpace(items[item.Name]["DisplayName"]), lang + item.Name);
            foreach (var type in walls.Keys)
                Check(!string.IsNullOrWhiteSpace(names[WallLoader.GetWall(type).Name + ".MapEntry"]), lang + type);
        }
        bool Protected(int x, int y)
        {
            bool fail = false;
            wallGuard.KillWall(x, y, Main.tile[x, y].WallType, ref fail);
            Check(fail != wallGuard.CanExplode(x, y, Main.tile[x, y].WallType), "Hammer and blast protection");
            return fail;
        }

        void Scan(Rectangle bounds, int room = -1)
        {
            WorldGen.RangeFrame(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
            for (int x = bounds.Left; x < bounds.Right; x++)
            for (int y = bounds.Top; y < bounds.Bottom; y++)
            {
                var t = Main.tile[x, y];
                if (walls.ContainsKey(t.WallType))
                {
                    seen.Add(t.WallType);
                    Check(!t.IsWallFullbright && t.WallFrameX <= 432 && t.WallFrameY <= 144, $"Wall frame {x},{y}");
                }
                if (!t.HasTile)
                    continue;
                Check(t.TileType is not (TileID.Campfire or TileID.Platforms or TileID.Benches or TileID.Tables
                    or TileID.Chairs or TileID.Torches), $"Old fixture {x},{y}");
                if (!tiles.TryGetValue(t.TileType, out var item))
                {
                    if (room is >= 14 and <= 18)
                        stations.Add(t.TileType);
                    continue;
                }
                var tile = TileLoader.GetTile(t.TileType);
                if (tile is GrovePlatformTile or GroveRoadTile)
                {
                    bool platform = tile is GrovePlatformTile;
                    Check(Main.tileSolid[t.TileType] && Main.tileSolidTop[t.TileType] == platform &&
                        TileID.Sets.Platforms[t.TileType] == platform && t.TileFrameX >= 0 &&
                        t.TileFrameX <= (platform ? 468 : 270) && (!platform || t.TileFrameY == 0), "Ground flags");
                    count[t.TileType] = count.GetValueOrDefault(t.TileType) + 1;
                    continue;
                }
                if (!TileObjectData.IsTopLeft(t))
                    continue;
                var data = TileObjectData.GetTileData(t);
                Rectangle area = new(x, y, data.Width, data.Height);
                int i = x + data.Origin.X, j = y + data.Origin.Y;
                Check(!Main.tileSolid[t.TileType] && guard.CanPlace(i, j, t.TileType) &&
                    TileObject.CanPlace(i, j, t.TileType, 0, 0, out _, onlyCheck: true, checkStay: true),
                    $"Invalid {item.Name} at {x},{y}");
                WorldGen.SquareTileFrame(i, j);
                for (int u = x; u < area.Right; u++)
                for (int v = y; v < area.Bottom; v++)
                {
                    Tile cell = Main.tile[u, v];
                    Check(cell.HasTile && cell.TileType == t.TileType && TileObjectData.GetTileStyle(cell) == 0 &&
                        TileObjectData.TopLeft(u, v) == new Terraria.DataStructures.Point16(x, y) &&
                        !GroveResident.OnRoute(u, v, true), $"Detached or obstructing {item.Name} {u},{v}");
                }
                for (int id = HarborMap.Count; id <= Grove.Secret; id++)
                    Check(!area.Intersects(HarborRoomGuard.Doorway(room < 0 ? Grove.Door(id) : Grove.Entry(id))),
                        $"Door {id} blocked by {item.Name}");
                if (tile is GroveFungusTile)
                {
                    float r = 0, g = 0, b = 0;
                    tile.ModifyLight(x + 1, y, ref r, ref g, ref b);
                    Check(b > r && r > g && g > 0, "Fungus glow");
                }
                if (tile is HarborSeat)
                    Check(TileID.Sets.CanBeSatOnForPlayers[t.TileType] &&
                        PlayerSittingHelper.GetSittingTargetInfo(Main.player[0], x, y, out int dir, out var feet, out _, out _) &&
                        feet.Y == area.Bottom * 16 && (data.Width != 1 || dir == (t.TileFrameX == 0 ? -1 : 1)),
                        $"Seat {x},{y}");
                if (tile is HarborLight lamp && !count.ContainsKey(t.TileType))
                    FurnishingTests.Switch(lamp, area, lamp is GroveTotemTile);
                count[t.TileType] = count.GetValueOrDefault(t.TileType) + 1;
            }
        }

        Scan(new(Grove.ShoreLeft, 890, Grove.Pier.X + 9 - Grove.ShoreLeft, 173));
        if (Grove.DeepForest)
            Crossings();
        bool Has<T>(int x, int y) where T : ModTile =>
            Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<T>();
        Check(Has<GroveHearthTile>(Grove.Fire.X, Grove.Fire.Y - 1) &&
            Has<GroveTotemTile>(Grove.Pier.X + 6, Grove.Pier.Y - 1), "Hearth and pier light");
        for (int dx = -28; dx <= 28; dx += 7)
            Check(Has<GroveLanternTile>(Grove.Center + dx, Grove.Deck + 1) &&
                Grove.HangingOffset(Grove.Center + dx + 1, Grove.Deck + 3, 3) == -6, $"Bridge light {dx}");
        foreach (int side in new[] { -1, 1 })
        {
            Check(Has<GroveBenchTile>(Grove.Center + side * 83, Grove.Deck - 1) &&
                Has<GroveMaskTile>(Grove.Center + side * 81, Grove.Deck - 15) &&
                Has<GroveLanternTile>(Grove.Center + side * 76, Grove.Deck - 10), $"Tree furnishings {side}");
            Check(Protected(Grove.Center + side * 75, HarborMap.Ground - 46), "Tree trunk");
            for (int step = 1; step <= Grove.Rise; step++)
            {
                Tile stair = Main.tile[Grove.Center + side * (Grove.Stair - step), HarborMap.Ground - step];
                Check(stair.TileType == ModContent.TileType<GrovePlatformTile>() &&
                    stair.Slope == (side < 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft), "Vine stair");
            }
        }
        for (int id = HarborMap.Count; id <= Grove.Secret; id++)
        {
            Scan(Grove.Interior(id), id);
            var entry = Grove.Entry(id);
            var door = Grove.Door(id);
            if (id < Grove.Secret)
                foreach (int side in new[] { -1, 1 })
                    Check(Has<GroveBannerTile>(entry.X + side * 7, entry.Y - 12), $"Banner {id}/{side}");
            if (id is 15 or 18)
                Check(Has<GroveMaskTile>(door.X, door.Y - (id == 15 ? 13 : 16)), $"Front mask {id}");
            Check(Protected(entry.X, entry.Y - 2) && Protected(door.X, door.Y - 2) &&
                Protected(entry.X + 10, entry.Y - 4) == (id == Grove.Secret), $"Protected doorway {id}");
        }
        Check(stations.IsSupersetOf([TileID.Sawmill, TileID.LivingLoom, TileID.Loom, TileID.DyeVat,
            TileID.WorkBenches, TileID.HeavyWorkBench, TileID.CookingPots]), "Missing crafting station");
        Check(seen.SetEquals(walls.Keys) && count.Keys.ToHashSet().SetEquals(tiles.Keys),
            "Missing " + string.Join(", ", tiles.Where(p => !count.ContainsKey(p.Key)).Select(p => p.Value.Name)));
        Check(count[(ushort)ModContent.TileType<GroveRoadTile>()] == Grove.Radius * 2 + 1, "Street coverage");
        Check(!guard.CanPlace(Grove.Door(15).X + 4, HarborMap.Ground - 1, ModContent.TileType<GroveBenchTile>()),
            "Bench overhangs door");
        var street = new GroveArt(GroveArt.Panels / 2, false);
        for (int y = 1; y <= 10; y++)
        for (int x = 10; x <= 25; x++)
            Check(street.Pixels[(GroveArt.Top - y) * GroveArt.Scale * GroveArt.Panel + GroveArt.Panel / 2 + x * GroveArt.Scale].A == 0,
                "Painted hearth behind removable hearth");
        Console.WriteLine($"PASS  {Grove.ShoreRight - Grove.ShoreLeft} wide, {seen.Count} Grove walls, {count.Count} tiles, {count.Values.Sum()} placements, " +
            "RGBA sheets, drops, slopes, anchors, wire, seats, patrols, doors and wall guards");
    }
}
