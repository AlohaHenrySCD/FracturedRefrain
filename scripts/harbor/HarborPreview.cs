// Optional offline map export. Terraria supplies tile colours and paint, the
// mod supplies the layers that are deliberately absent from the vanilla map.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.ObjectData;

internal static class HarborPreview
{
    private const int Left = HarborMap.Left - 122, Top = 724, Width = 1024, Height = 372;
    private const int Scale = 8, W = Width * Scale, H = Height * Scale;
    private static int X(int tile) => (tile - Left) * Scale;
    private static int Y(int tile) => (tile - Top) * Scale;

    internal static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        var map = MapColors(Left, Top, Width, Height);
        Save(map, Width, Height, Path.Combine(folder, "map.png"));
        var preview = new Panorama();
        preview.Render(map);
        Save(preview.Pixels, W, H, Path.Combine(folder, "port.png"));
        foreach (bool open in new[] { false, true })
        {
            var door = HarborFacade.BeaconDoor(open);
            Save(door.Pixels, door.Width, door.Height, Path.Combine(folder, open ? "beacon-open.png" : "beacon.png"));
        }
    }

    internal static Color[] MapColors(int left, int top, int width, int height)
    {
        MapHelper.Initialize();
        Main.Map = new WorldMap(Main.maxTilesX, Main.maxTilesY);
        var map = new Color[width * height];
        for (int row = 0; row < height; row++)
        for (int col = 0; col < width; col++)
        {
            int x = left + col, y = top + row;
            Tile t = Main.tile[x, y];
            if (t.HasTile && TileLoader.GetTile(t.TileType) is HarborFurniture furnishing)
            {
                map[row * width + col] = furnishing.MapColor;
                continue;
            }
            if (t.HasTile && HarborFixtures.GroveTiles.ContainsKey(t.TileType))
            {
                map[row * width + col] = TileID.Sets.Platforms[t.TileType] ? new(167, 107, 57) : new(117, 104, 77);
                continue;
            }
            if (!t.HasTile && WallLoader.GetWall(t.WallType) is FracturedRefrain.Common.ShamanGrove.GroveWall grove)
            {
                map[row * width + col] = grove.MapColor;
                continue;
            }
            Main.Map.Update(x, y, 255);
            MapTile tile = Main.Map[x, y];
            map[row * width + col] = MapHelper.GetMapTileXnaColor(ref tile);
            if (!t.HasTile && HarborFixtures.Finishes.TryGetValue(t.WallType, out var finish))
                map[row * width + col] = finish.MapColor;
        }
        return map;
    }

    // One fixed camera, no parallax. The sky and glass are separate from the
    // world map. Use the same eight-texel elevations that the game uploads.
    private sealed class Panorama
    {
        internal readonly Color[] Pixels = new Color[W * H];

        private void Draw(Color[] image, int stride, Rectangle dest, bool mirror = false,
            int rows = 0, float opacity = 1, Color? tint = null, bool premultiplied = false)
        {
            int height = rows == 0 ? image.Length / stride : rows;
            var clip = Rectangle.Intersect(dest, new Rectangle(0, 0, W, H));
            var wash = tint ?? Color.White;
            for (int y = clip.Top; y < clip.Bottom; y++)
            {
                int line = (y - dest.Top) * height / dest.Height * stride;
                for (int x = clip.Left; x < clip.Right; x++)
                {
                    int u = (x - dest.Left) * stride / dest.Width;
                    Color c = image[line + (mirror ? stride - u - 1 : u)];
                    if (c.A == 0)
                        continue;
                    if (premultiplied && c.A < 255)
                        c = new Color(c.R * 255 / c.A, c.G * 255 / c.A, c.B * 255 / c.A, (int)c.A);
                    Color lit = new(c.R * wash.R / 255, c.G * wash.G / 255, c.B * wash.B / 255);
                    int i = y * W + x;
                    Pixels[i] = Color.Lerp(Pixels[i], lit, c.A * opacity / 255f);
                }
            }
        }

        private void Block(int x, int y, int w, int h, Color color)
        {
            for (int j = y; j < y + h; j++)
                Array.Fill(Pixels, color, j * W + x, w);
        }

        private void Background()
        {
            int water = Y(HarborMap.Sea), horizon = water - H / 7;
            Draw(Art("Vault", 1280, 352), 1280, new(0, 0, W, horizon));
            Draw(Art("Veil", 1024, 192), 1024, new(0, 0, W, horizon * 3 / 4), opacity: .54f);
            Draw(Art("Moon", 192, 192), 192, new(W / 8, horizon / 5, H / 4, H / 4));
            Draw(Art("Ocean", 640, 144), 640, new(0, horizon, W, water - horizon));
            Draw(Art("Sound", 1280, 160), 1280, new(0, horizon - W * 106 / 1280, W, W / 8));
            var depth = Art("Deep", 1024, 448);
            var beams = Art("Beams", 640, 320);
            for (int x = 0; x < W; x += 1024)
            {
                Draw(depth, 1024, new(x, water, 1024, 448));
                Draw(beams, 640, new(x, water, 1024, 512));
            }
            var hill = Art("Hillside", 2172, 724);
            foreach (var (x, floor, width, mirror) in StarTideBackdrop.Hills)
            {
                int w = width * Scale;
                Draw(hill, 2172, new(X(x), Y(floor) - w / 3, w, w / 3),
                    mirror, 656, .92f, new Color(206, 207, 252));
            }
        }

        private void Street()
        {
            var arches = new[] { HarborFacade.Arcade(true), HarborFacade.Arcade(false) };
            const int tier = HarborCity.Tier;
            foreach (var (left, right, floor, bays) in HarborCity.Galleries)
            for (int i = 0; i < bays; i++)
            {
                int a = left + (right - left) * i / bays;
                int b = left + (right - left) * (i + 1) / bays + (i == bays - 1 ? 1 : 0);
                var arch = arches[(i + bays) % 2];
                Draw(arch.Pixels, arch.Width, new(X(a), Y(floor), (b - a) * Scale, tier * Scale), i % 3 == 1);
            }
            var stair = HarborFacade.StairWall();
            foreach (var (x, floor, sign) in HarborCity.Flights)
                Draw(stair.Pixels, stair.Width, new(X(x + (sign > 0 ? 1 : -tier)), Y(floor - tier),
                    tier * Scale, tier * Scale), sign < 0);

            foreach (var scene in HarborFacade.Quay)
            {
                var art = scene.Paint();
                Rectangle bounds = scene.Bounds;
                Draw(art.Pixels, art.Width, new((bounds.X - Left * 16) / 2, (bounds.Y - Top * 16) / 2,
                    art.Width, art.Height), premultiplied: true);
            }
            for (int id = 0; id < HarborMap.Count; id++)
            {
                var facade = new HarborFacade(id);
                Point door = HarborCity.Door(id);
                int cx = X(door.X) + Scale / 2, y = Y(door.Y);
                int width = facade.Width * Scale / 8, height = facade.Height * Scale / 8;
                Color light = HarborAurora.Light(door.X * 16 + 8, 0);
                Draw(facade.Pixels, facade.Width, new(cx - width / 2, y - height, width, height),
                    tint: Color.Lerp(Color.White, light, .15f));
                Color wood = HarborFacade.Joinery(id);
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = cx + (side == 1 ? 0 : -18);
                    Block(x, y - 42, 18, 42, wood);
                    for (int k = 0; k < 4; k++)
                        Block(x + k * 4, y - 41, 1, 41, new Color(82, 61, 75));
                    for (int k = 0; k < 3; k++)
                        Block(x, y - 39 + k * 17, 18, 2, new Color(30, 38, 66));
                    Block(x + (side == 1 ? 2 : 14), y - 18, 2, 4, new Color(254, 187, 98));
                }
            }
        }

        // Show the first hull tied up, without building it or changing the world.
        private void MooredShip()
        {
            void Fill(int x, int y, int w, int h, Color c) =>
                Block(x / 2, y / 2, Math.Max(1, w / 2), Math.Max(1, h / 2), c);
            void Stroke(int x, int y, int a, int b, Color c, int size)
            {
                int steps = Math.Max(Math.Abs(a - x), Math.Abs(b - y));
                for (int i = 0; i <= steps; i++)
                    Fill(x + (a - x) * i / steps, y + (b - y) * i / steps, size, size, c);
            }
            void Star(int x, int y, Color c)
            {
                Fill(x - 11, y, 22, 2, c);
                Fill(x, y - 14, 2, 28, c);
                Fill(x - 4, y - 4, 8, 8, Color.FloralWhite);
            }
            int ship = HarborShip.Mooring(0) - Left * 16, sea = (HarborMap.Sea - Top) * 16;
            HarborView.Gangplank(ship, sea, 0, 0, 1, Fill, Stroke);
            HarborView.DrawShip(ship, sea, 0, default, Fill, Stroke, Star);
        }

        internal void Render(Color[] map)
        {
            Background();
            var furniture = new Dictionary<ushort, Color[]>();
            foreach (var (type, item) in HarborFixtures.Furniture)
            {
                var data = TileObjectData.GetTileData(type, 0);
                furniture[type] = ReadPng($"Content/Tiles/Harbor/{item.Name}Tile.png",
                    data.CoordinateFullWidth * data.StyleMultiplier, data.CoordinateFullHeight);
            }
            var finishes = new Dictionary<ushort, Color[]>();
            foreach (var (type, wall) in HarborFixtures.Finishes)
                finishes[type] = ReadPng($"Content/Walls/Harbor/{wall.GetType().Name}.png", 468, 180);
            // Draw actual walls (including the towers, orrery and slipway)
            // first. All real blocks, platforms and torches remain in front.
            foreach (bool foreground in new[] { false, true })
            {
                if (foreground)
                    Street();
                for (int y = Top; y < Top + Height; y++)
                for (int x = Left; x < Left + Width; x++)
                {
                    Tile t = Main.tile[x, y];
                    if (foreground ? !t.HasTile : t.WallType == WallID.None)
                        continue;
                    if (!foreground && finishes.TryGetValue(t.WallType, out var atlas))
                    {
                        // Fixture IDs stand in for ModWalls, so run their frame hook explicitly.
                        int style = 0, n = 0;
                        HarborFixtures.Finishes[t.WallType].WallFrame(x, y, false, ref style, ref n);
                        t.WallFrameNumber = n;
                        Framing.WallFrame(x, y);
                        for (int j = 0; j < 16; j++)
                        for (int i = 0; i < 16; i++)
                        {
                            var texel = atlas[(t.WallFrameY + 2 * j) * 468 + t.WallFrameX + 2 * i];
                            if (texel.A != 0)
                                Pixels[(Y(y) + j - 4) * W + X(x) + i - 4] = texel;
                        }
                        continue;
                    }
                    Color color = map[(y - Top) * Width + x - Left];
                    // MapHelper picks a single colour per cell. Restore the
                    // wall under platforms before drawing their thinner treads.
                    if (!foreground && t.HasTile)
                    {
                        var wall = MapTile.Create(MapHelper.wallLookup[t.WallType], 255, t.WallColor);
                        color = MapHelper.GetMapTileXnaColor(ref wall);
                    }
                    int u = X(x), v = Y(y);
                    if (foreground && furniture.TryGetValue(t.TileType, out var sheet))
                    {
                        var data = TileObjectData.GetTileData(t.TileType, 0);
                        int stride = data.CoordinateFullWidth * data.StyleMultiplier;
                        for (int j = 0; j < Scale; j++)
                        for (int i = 0; i < Scale; i++)
                        {
                            var texel = sheet[(t.TileFrameY + 2 * j) * stride + t.TileFrameX + 2 * i];
                            if (texel.A != 0)
                                Pixels[(v + j) * W + u + i] = texel;
                        }
                    }
                    else if (foreground && t.TileType == TileID.Platforms)
                    {
                        if (x is >= HarborMap.PierStart and <= HarborMap.PierEnd)
                        {
                            if (y > HarborMap.Ground)
                            {
                                Block(u, v, Scale, 6, new Color(107, 60, 48));
                                Block(u, v, Scale, 2, new Color(234, 167, 91));
                            }
                            continue; // The timber cap already follows the top platforms.
                        }
                        Block(u, v, Scale, 3, new Color(255, 240, 214));
                        Block(u, v + 3, Scale, 2, new Color(126, 108, 144));
                    }
                    else if (foreground && y >= HarborMap.Ground)
                    {
                        // Shade the cut through the quay without hiding its profile.
                        float shade = Math.Clamp((y - HarborMap.Ground) / 32f, 0, 1);
                        Color rock = Color.Lerp(color, new Color(18, 29, 66), .22f + .67f * shade);
                        Block(u, v, Scale, Scale, rock);
                        if (!Main.tile[x, y - 1].HasTile)
                            Block(u, v, Scale, 1, new Color(255, 235, 177));
                    }
                    else
                        Block(u, v, Scale, Scale, color);
                }
            }
            for (int id = 0; id < HarborMap.Count; id++)
                Mark(HarborCity.Door(id), new(254, 187, 98));
            var blue = new Color(117, 219, 255);
            MooredShip();
            Mark(HarborCity.Berth, blue);
            Point gate = HarborMap.ReturnGate;
            Mark(gate, blue);
            for (int i = 0; i < 32; i++)
            {
                float angle = MathHelper.TwoPi * i / 32;
                Block(X(gate.X) + 4 + (int)(12 * MathF.Sin(angle)),
                    Y(gate.Y) - 22 + (int)(20 * MathF.Cos(angle)), 2, 2, blue);
            }
        }

        private void Mark(Point door, Color color)
        {
            int x = X(door.X) + Scale / 2, y = Y(door.Y) - 41;
            Block(x - 6, y, 13, 1, color);
            Block(x, y - 7, 1, 14, color);
            Block(x - 1, y - 1, 3, 3, Color.FloralWhite);
        }
    }

    private static Color[] Art(string name, int width, int height) =>
        ReadPng($"Assets/Backgrounds/Harbor/{name}.png", width, height);

    internal static Color[] ReadPng(string name, int width, int height)
    {
        var info = new ProcessStartInfo("magick") { UseShellExecute = false, RedirectStandardOutput = true };
        info.ArgumentList.Add(Path.GetFullPath(name));
        info.ArgumentList.Add("-depth");
        info.ArgumentList.Add("8");
        info.ArgumentList.Add("rgba:-");
        using var decoder = Process.Start(info);
        Color[] pixels = new Color[width * height];
        using var output = decoder.StandardOutput.BaseStream;
        output.ReadExactly(MemoryMarshal.AsBytes(pixels.AsSpan()));
        if (output.ReadByte() != -1)
            throw new InvalidDataException($"Unexpected texture size for {name}.");
        decoder.WaitForExit();
        if (decoder.ExitCode != 0)
            throw new IOException($"Cannot decode {name}.");
        return pixels;
    }

    // ImageMagick only handles the PNG codec. No graphics device or local save needed.
    internal static void Save(Color[] pixels, int width, int height, string path)
    {
        var info = new ProcessStartInfo("magick") { UseShellExecute = false, RedirectStandardInput = true };
        info.ArgumentList.Add("-size");
        info.ArgumentList.Add($"{width}x{height}");
        info.ArgumentList.Add("-depth");
        info.ArgumentList.Add("8");
        info.ArgumentList.Add("rgba:-");
        info.ArgumentList.Add(Path.GetFullPath(path));
        using var encoder = Process.Start(info);
        using (var input = encoder.StandardInput.BaseStream)
            input.Write(MemoryMarshal.AsBytes(pixels.AsSpan()));
        encoder.WaitForExit();
        if (encoder.ExitCode != 0)
            throw new IOException($"PNG export failed for {path}");
        Console.WriteLine($"{path} ({width}×{height})");
    }
}
