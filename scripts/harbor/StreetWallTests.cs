using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Subworlds;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Harbor;

// Exercise each painter in isolation so an overlapping street layer cannot
// conceal a hole in the elevation under test.
internal sealed partial class HarborCity
{
    private static void Check(bool ok, string problem)
    {
        if (!ok)
            throw new InvalidOperationException(problem);
    }

    private static void CheckCoverage(int version)
    {
        Dictionary<Point, Finish> walls = new();
        var painter = new HarborCity(walls, oldLamps: !HarborSystem.CompactQuay);
        void Covered(string label, Func<int, int, bool> opaque)
        {
            int count = 0;
            foreach (var (p, finish) in walls)
            {
                if (finish.Wall == WallID.None)
                    continue;
                count++;
                // Work in world pixels. The wall covers its tile plus 8px on every side.
                for (int y = p.Y * 16 - 8; y < p.Y * 16 + 24; y++)
                for (int x = p.X * 16 - 8; x < p.X * 16 + 24; x++)
                    if (!opaque(x, y))
                        throw new InvalidOperationException($"v{version} {label} wall {p} exposed at {x},{y}");
            }
            Check(count > 0, $"Empty {label}");
            walls.Clear();
        }
        static bool Pixel(HarborFacade art, int x, int y, int width, bool flip = false)
        {
            if (x < 0 || y < 0 || x >= width || y >= art.Height * 2)
                return false;
            int u = x * art.Width / width;
            return art.Pixels[y / 2 * art.Width + (flip ? art.Width - 1 - u : u)].A == 255;
        }

        if (HarborSystem.LegacyRooms)
            return; // v1 has no overlaid textures.
        for (int id = 0; id < HarborMap.Count; id++)
        {
            House h = Building(id);
            var art = new HarborFacade(id);
            painter.Facade(id);
            foreach (var edge in Perimeter(id))
                if (edge.Wall)
                    walls[new Point(edge.X, edge.Y)] = edge.Type;
            int left = (h.X - h.Radius) * 16, top = (h.Eave - h.Crown - 4) * 16;
            Covered($"house {id}", (x, y) => Pixel(art, x - left, y - top, art.Width * 2));
        }
        if (!HarborSystem.Terraced)
            return;
        var stairs = HarborFacade.StairWall();
        foreach (var (start, floor, dir) in Flights)
        {
            painter.Stairs(start, floor, dir, Tier);
            int left = start + (dir > 0 ? 1 : -Tier);
            Covered($"stairs {start}", (x, y) => Pixel(stairs, x - left * 16, y - (floor - Tier) * 16, Tier * 16, dir < 0));
        }
        var arches = new[] { HarborFacade.Arcade(true), HarborFacade.Arcade(false) };
        foreach (var (left, right, floor, bays) in Galleries)
        {
            painter.Bridge(left, right, floor, bays);
            Covered($"gallery {left}", (x, y) =>
            {
                for (int i = 0; i < bays; i++)
                {
                    int a = left + (right - left) * i / bays;
                    int b = left + (right - left) * (i + 1) / bays + (i == bays - 1 ? 1 : 0);
                    if (x >= a * 16 && x < b * 16)
                        return Pixel(arches[(i + bays) % 2], x - a * 16, y - floor * 16, (b - a) * 16, i % 3 == 1);
                }
                return false;
            });
        }
    }

    internal static void CheckStreetWalls(HarborSystem system, StarSeaSubworld sea, HarborPlayer player)
    {
        for (int version = 1; version <= 6; version++)
        {
            system.ClearWorld();
            var tag = new TagCompound
            {
                ["HarborVersion"] = version,
                ["HarborFinishes"] = version % 2 == 0,
                ["HarborFurnishings"] = true
            };
            system.LoadWorldData(tag);
            CheckCoverage(version);
            for (int x = 2800; x < 3600; x++)
            for (int y = 750; y < HarborMap.Ground; y++)
                Main.tile[x, y].ClearEverything();
            bool oldLamps = !HarborSystem.CompactQuay;
            new HarborCity(oldLamps: oldLamps, originalOutline: true).PaintCity(rooms: false);
            var expected = new Dictionary<Point, Finish>();
            if (!tag.GetBool("HarborFinishes"))
            {
                // Simulate a world predating both the inset and the seven custom materials.
                new HarborCity(expected, oldLamps: oldLamps, originalOutline: true).PaintCity(rooms: false);
                foreach (var (p, finish) in expected)
                {
                    if (finish.OldWall == WallID.None)
                        continue;
                    Tile tile = Main.tile[p.X, p.Y];
                    tile.WallType = finish.OldWall;
                    tile.WallColor = finish.OldPaint;
                }
                expected.Clear();
            }
            new HarborCity(expected, oldLamps: oldLamps).PaintCity(rooms: false);

            House first = Building(0);
            int west = first.X - first.Radius;
            Tile corner = Main.tile[west, first.Eave], paint = Main.tile[west, first.Eave + 1];
            Tile built = Main.tile[west, first.Eave + 2], hidden = Main.tile[west, first.Eave + 3];
            Check(corner.WallType != WallID.None, "Missing original outline");
            if (version > 1)
            {
                paint.WallColor = PaintID.RedPaint;
                built.WallType = WallID.Wood;
                hidden.IsWallInvisible = true;
                corner.HasTile = true;
                corner.TileType = TileID.Stone;
            }
            Main.netMode = NetmodeID.MultiplayerClient;
            HarborSystem.RefreshFinishes();
            Check(corner.WallType != WallID.None, "Client changed street walls");
            Main.netMode = NetmodeID.SinglePlayer;
            sea.PostReadFile();
            if (version > 1)
            {
                Check(corner.WallType == WallID.None && corner.HasTile && corner.TileType == TileID.Stone &&
                    paint.WallType == WallID.MarbleBlock && paint.WallColor == PaintID.RedPaint &&
                    built.WallType == WallID.Wood && hidden.IsWallInvisible && hidden.WallType == WallID.MarbleBlock,
                    $"Player edits or old facade v{version}");
            }
            for (int x = 2800; x < 3600; x++)
            for (int y = 750; y < HarborMap.Ground; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile && tile.TileType == TileID.Torches && tile.WallType == WallID.None)
                    throw new InvalidOperationException($"Unsupported torch v{version} at {x},{y}");
                if (version > 1 && x == west && y > first.Eave && y <= first.Eave + 3)
                    continue;
                Finish finish = expected.GetValueOrDefault(new(x, y));
                if (tile.WallType != finish.Wall || tile.WallColor != finish.Paint || tile.IsWallFullbright != finish.Lit)
                    throw new InvalidOperationException($"Migration differs from new street v{version} at {x},{y}");
            }
            for (byte id = 0; id < HarborMap.Count; id++)
            {
                Check(Intact(id) && !HarborSystem.Broken(id), $"False breach v{version} house {id}");
                int dx = -Building(id).Radius + (version == 1 ? 0 : 1);
                int x = Building(id).X + dx;
                int y = Door(id).Y - 3;
                Main.tile[x, y].WallType = WallID.None;
                Check(!Intact(id), $"Side breach v{version} house {id}");
                player.Player.Bottom = Door(id).ToWorldCoordinates(8, 0);
                player.Delay = 0;
                HarborSystem.Handle(player.Player, HarborAction.Door, id);
                Check(HarborSystem.Broken(id) && player.Room == -1, $"Closure v{version} house {id}");
                player.Delay = 0;
                HarborSystem.Handle(player.Player, HarborAction.Restore, id);
                Check(Intact(id) && !HarborSystem.Broken(id), $"Repair v{version} house {id}");
            }

            var saved = new TagCompound();
            system.SaveWorldData(saved);
            Check(saved.GetBool("HarborInsetWalls") && saved.GetInt("HarborVersion") == version, "Inset marker");
            if (version > 1)
                corner.WallType = WallID.GraniteBlock;
            saved["Closed"] = 1;
            system.ClearWorld();
            system.LoadWorldData(saved);
            sea.PostReadFile();
            Check(HarborSystem.Broken(0) && Intact(0), "Reload reopened a closed house");
            Check(version == 1 || corner.WallType == WallID.GraniteBlock, "Second load removed replacement wall");
            Console.WriteLine($"PASS  v{version} street walls, migration, player edits, reload and 14 closures and repairs");
        }
    }
}
