using System;
using System.Collections.Generic;
using System.Linq;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Content.Tiles.Harbor;
using FracturedRefrain.Content.Tiles.ShamanGrove;
using FracturedRefrain.Content.Walls.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

internal static class FurnishingTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static bool Has<T>(int x, int y) where T : ModTile =>
        Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<T>();

    internal static void Run(HarborSystem system, StarSeaSubworld sea)
    {
        Wiring.Initialize();
        HarborVendor[] shops = [new HarborNoya(), new HarborAda(), new HarborMia(), new HarborRoy(), new HarborBruno()];
        var goods = shops.SelectMany(v => v.Furnishings()).ToArray();
        var fixtures = HarborFixtures.Furniture;
        Check(goods.Length == 11 && fixtures.Count == 11 && goods.Distinct().Count() == goods.Length, "Furniture assortment");
        foreach (var (type, item) in fixtures)
            Check(goods.Contains(item.Type) && item.Item.value > 0 && item.Item.createTile == type &&
                TileLoader.GetItemDropFromTypeAndStyle(type) == item.Type && !Main.tileSolid[type], item.Name);

        var seen = new Dictionary<ushort, int>();
        var street = new HashSet<ushort>();
        var guard = new HarborRoomGuard();
        int displays = 0;
        void Verify(Rectangle bounds, int room = -1)
        {
            int count = 0;
            for (int i = bounds.Left; i < bounds.Right; i++)
            for (int j = bounds.Top; j < bounds.Bottom; j++)
            {
                Tile t = Main.tile[i, j];
                if (!t.HasTile)
                    continue;
                if (room >= 0)
                    Check(t.TileType is not (TileID.Lamps or TileID.Tables or TileID.Chairs or TileID.Benches),
                        $"Unconverted furniture at {i},{j}");
                if (TileLoader.GetTile(t.TileType) is not HarborFurniture tile)
                    continue;
                var data = TileObjectData.GetTileData(t);
                if (!TileObjectData.IsTopLeft(t))
                    continue;
                int x = i + data.Origin.X, y = j + data.Origin.Y;
                Rectangle area = new(i, j, data.Width, data.Height);
                Check(TileObject.CanPlace(x, y, tile.Type, 0, 0, out _, onlyCheck: true, checkStay: true),
                    $"Invalid {tile.Name} anchor at {i},{j}");
                if (room >= 0)
                    Check(guard.CanPlace(x, y, tile.Type), $"Guard rejected {tile.Name} in {room}");
                else
                {
                    street.Add(tile.Type);
                    for (int id = 0; id < HarborMap.Count; id++)
                    {
                        var d = HarborCity.Door(id);
                        Check(!area.Intersects(new Rectangle(d.X - 3, d.Y - 5, 7, 6)), $"Occupied door {id}");
                    }
                }
                if (data.AnchorBottom.tileCount != 0)
                    for (int a = i; a < area.Right; a++)
                        Check(Main.tile[a, area.Bottom].Slope == SlopeType.Solid, $"Stair anchor at {a},{area.Bottom}");
                WorldGen.SquareTileFrame(x, y);
                for (int a = i; a < area.Right; a++)
                for (int b = j; b < area.Bottom; b++)
                {
                    Tile cell = Main.tile[a, b];
                    Check(cell.HasTile && cell.TileType == tile.Type && TileObjectData.TopLeft(a, b) == new Terraria.DataStructures.Point16(i, j)
                        && TileObjectData.GetTileStyle(cell) == 0, $"Detached {tile.Name} at {a},{b}");
                }
                if (tile is HarborTeaTableTile && Main.tile[i, j - 1].HasTile)
                    displays++;
                if (tile is HarborSeat)
                {
                    Check(PlayerSittingHelper.GetSittingTargetInfo(Main.player[0], i, j, out int dir, out var feet, out _, out _) &&
                        feet.Y == area.Bottom * 16 && (data.Width != 1 || dir == (t.TileFrameX == 0 ? -1 : 1)),
                        $"Seat alignment {i},{j}");
                }
                if (tile is HarborLight lamp && !seen.ContainsKey(tile.Type))
                    Switch(lamp, area);
                seen[tile.Type] = seen.GetValueOrDefault(tile.Type) + 1;
                count++;
            }
            Check(count > 0, $"No furnishings in room {room}");
        }
        Verify(new(2820, 800, 877, 244));
        for (int id = 0; id < HarborMap.Count; id++)
        {
            var room = HarborCity.Interior(id);
            WorldGen.RangeFrame(room.Left, room.Top, room.Right, room.Bottom);
            Verify(room, id);
        }
        var entry = HarborCity.Entry(0);
        Check(!guard.CanPlace(entry.X + 4, entry.Y - 1, ModContent.TileType<HarborBenchTile>()), "Overhanging doorway");
        Check(seen.Count == fixtures.Count && displays > 0 && street.Count >= 8, "Missing street or tabletop furnishings");
        Check(Has<HarborLamppostTile>(3608, 1043) && Has<HarborBenchTile>(3630, 1043) &&
            Has<HarborStarLanternTile>(2962, 1036) && Has<HarborBenchTile>(2992, 1007), "Jetty, door and gallery");
        Console.WriteLine($"PASS  {seen.Values.Sum()} furnishings, {displays} tabletop displays, 14 rooms, door clearance, " +
            "seats, lighting, wire, drops and shops");
        Ceiling();
        OldSave(system, sea);
    }

    internal static void Switch(HarborLight light, Rectangle area, bool green = false)
    {
        int x = area.Left - 1, y = area.Top;
        Tile trigger = Main.tile[x, y], first = Main.tile[x + 1, y], second = Main.tile[x + 1, y + 1];
        trigger.RedWire = first.RedWire = second.RedWire = true;
        foreach (bool off in new[] { true, false })
        {
            Wiring.TripWire(x, y, 1, 1);
            WorldGen.SquareTileFrame(x + 1, y);
            if (light is GroveHearthTile)
            {
                Main.SceneMetrics.HasCampfire = false;
                light.NearbyEffects(x + 1, y, closer: false);
                Check(Main.SceneMetrics.HasCampfire == !off, "Hearth buff tracks the switch");
                Main.SceneMetrics.HasCampfire = false;
            }
            int glow = 0;
            for (int i = area.Left; i < area.Right; i++)
            for (int j = area.Top; j < area.Bottom; j++)
            {
                Tile t = Main.tile[i, j];
                Check(t.HasTile && t.TileFrameX == (i - area.Left + (off ? area.Width : 0)) * 18 &&
                    TileObjectData.GetTileStyle(t) == 0, $"Wire state at {i},{j}");
                float r = 0, g = 0, b = 0;
                light.ModifyLight(i, j, ref r, ref g, ref b);
                if (green ? g > b && b > r && r > 0 : r > g && g > b && b > 0)
                    glow++;
            }
            Check(glow == (off ? 0 : 1), $"Light count {light.Name}");
        }
        trigger.RedWire = first.RedWire = second.RedWire = false;
    }

    private static void Ceiling()
    {
        foreach (int type in new[] { ModContent.TileType<HarborStarLanternTile>(), ModContent.TileType<HarborTrailingVineTile>() })
        foreach (ushort support in new ushort[] { TileID.MarbleBlock, TileID.Platforms })
        {
            const int x = 2800, y = 800;
            Check(!TileObject.CanPlace(x, y, type, 0, 1, out _), "Unsupported ceiling");
            Main.tile[x, y - 1].ResetToType(support);
            Check(TileObject.CanPlace(x, y, type, 0, 1, out var obj) && TileObject.Place(obj), "Ceiling placement");
            WorldGen.SquareTileFrame(x, y);
            Check(Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type, "Ceiling frame");
            for (int i = x - 1; i <= x + 1; i++)
            for (int j = y - 1; j <= y + 4; j++)
                Main.tile[i, j].ClearTile();
        }
    }

    private static void OldSave(HarborSystem system, StarSeaSubworld sea)
    {
        var tag = new TagCompound();
        system.SaveWorldData(tag);
        Check(tag.Remove("HarborFurnishings") && tag.GetBool("HarborFinishes"), "New save marker");
        void Clear(int x, int width, int height)
        {
            for (int i = x - 1; i < x - 1 + width; i++)
            for (int j = 1044 - height; j < 1044; j++)
                Main.tile[i, j].ClearTile();
        }
        void OldLamp(int x, int y, int bottom)
        {
            for (int j = y - 1; j <= bottom; j++)
            for (int i = x - 1; i <= x + 1; i++)
            {
                if (j >= y + 2 && i != x)
                    continue;
                var t = Main.tile[i, j];
                t.ClearTile();
                t.WallType = i != x || j > y + 2 ? ModContent.GetInstance<MarinerBrassWall>().Type :
                    j == y + 2 ? ModContent.GetInstance<AstrolabeGiltWall>().Type : ModContent.GetInstance<LanternAmberWall>().Type;
                t.IsWallFullbright = i == x && j <= y + 2;
            }
            WorldGen.PlaceTile(x, y, TileID.Torches, mute: true);
            Check(Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Torches, "Old fixture torch");
        }
        OldLamp(3198, 891, 893);
        foreach (int x in new[] { 2845, 2910, 2933 })
        {
            Clear(x, 3, 9);
            OldLamp(x, 1035, 1043);
        }
        Tile paint = Main.tile[2909, 1034], wired = Main.tile[2933, 1038];
        paint.WallColor = PaintID.RedPaint;
        wired.RedWire = true;
        Clear(3630, 3, 2);
        Clear(3642, 2, 2);
        Main.tile[3641, 1043].ResetToType(TileID.Containers);
        system.LoadWorldData(tag);
        Main.netMode = NetmodeID.MultiplayerClient;
        HarborSystem.RefreshFinishes();
        Check(!Main.tile[3630, 1043].HasTile && Main.tile[2845, 1035].TileType == TileID.Torches, "Client upgraded street");
        Main.netMode = NetmodeID.SinglePlayer;
        sea.PostReadFile();
        WorldGen.SquareTileFrame(3198, 891);
        Check(Has<HarborStarLanternTile>(3198, 891) && Main.tile[3198, 893].WallType == WallID.None &&
            Main.tile[3198, 891].WallType == ModContent.GetInstance<TideShingleWall>().Type, "Old garland upgrade");
        Check(Has<HarborLamppostTile>(2845, 1043) && !Main.tile[2845, 1034].HasTile &&
            Main.tile[2845, 1035].WallType == WallID.None && Has<HarborBenchTile>(3630, 1043), "Old street upgrade");
        Check(Main.tile[2909, 1034].WallColor == PaintID.RedPaint && Main.tile[2910, 1035].TileType == TileID.Torches &&
            Main.tile[2933, 1038].RedWire && Main.tile[2933, 1035].TileType == TileID.Torches &&
            Main.tile[3641, 1043].TileType == TileID.Containers && !Main.tile[3642, 1043].HasTile, "Damaged player edit");
        var saved = new TagCompound();
        system.SaveWorldData(saved);
        Clear(3630, 3, 2);
        system.LoadWorldData(saved);
        sea.PostReadFile();
        Check(saved.GetBool("HarborFurnishings") && saved.GetInt("HarborVersion") == 6 && !Main.tile[3630, 1043].HasTile,
            "Restored a player-mined bench");
        Main.tile[3641, 1043].ClearTile();
        Console.WriteLine("PASS  Ceiling anchors, old lamps, empty site, wiring, paint, chest, client and reload");
    }
}
