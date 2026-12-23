// Optional offline map export. Terraria supplies tile colours and paint, the
// mod supplies the layers that are deliberately absent from the vanilla map.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Map;

internal static class HarborPreview
{
    private const int Left = HarborMap.Left - 122, Top = 724, Width = 1024, Height = 372;
    private const int Scale = 4, W = Width * Scale, H = Height * Scale;
    private static int X(int tile) => (tile - Left) * Scale;
    private static int Y(int tile) => (tile - Top) * Scale;

    internal static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        MapHelper.Initialize();
        Main.Map = new WorldMap(Main.maxTilesX, Main.maxTilesY);
        var map = new Color[Width * Height];
        for (int row = 0; row < Height; row++)
        for (int col = 0; col < Width; col++)
        {
            int x = Left + col, y = Top + row;
            Main.Map.Update(x, y, 255);
            MapTile tile = Main.Map[x, y];
            map[row * Width + col] = MapHelper.GetMapTileXnaColor(ref tile);
        }
        Save(map, Width, Height, Path.Combine(folder, "map.png"));
        var preview = new Panorama();
        preview.Render(map);
        Save(preview.Pixels, W, H, Path.Combine(folder, "port.png"));
    }

    // One fixed camera, no parallax. The sky and glass are separate from the
    // world map. Use the same eight-texel elevations that the game uploads.
    private sealed class Panorama
    {
        internal readonly Color[] Pixels = new Color[W * H];

        private void Draw(Color[] image, int stride, Rectangle dest, bool mirror = false,
            int rows = 0, float opacity = 1, Color? tint = null)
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
                Block(cx - 9, y - 21, 18, 21, wood);
                Block(cx, y - 21, 1, 21, new Color(30, 38, 66));
                for (int k = 0; k < 3; k++)
                    Block(cx - 9, y - 19 + k * 8, 18, 1, new Color(30, 38, 66));
                Block(cx - 1, y - 9, 3, 2, Color.Gold);
            }
        }

        internal void Render(Color[] map)
        {
            Background();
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
                    Color color = map[(y - Top) * Width + x - Left];
                    // MapHelper picks a single colour per cell. Restore the
                    // wall under platforms before drawing their thinner treads.
                    if (!foreground && t.HasTile)
                    {
                        var wall = MapTile.Create(MapHelper.wallLookup[t.WallType], 255, t.WallColor);
                        color = MapHelper.GetMapTileXnaColor(ref wall);
                    }
                    int u = X(x), v = Y(y);
                    if (foreground && t.TileType == TileID.Platforms)
                    {
                        Block(u, v, Scale, 2, new Color(255, 233, 186));
                        Block(u, v + 2, Scale, 1, new Color(126, 108, 144));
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
            Mark(HarborCity.Berth, blue);
            Point gate = HarborMap.ReturnGate;
            Mark(gate, blue);
            for (int i = 0; i < 32; i++)
            {
                float angle = MathHelper.TwoPi * i / 32;
                Block(X(gate.X) + 2 + (int)(6 * MathF.Sin(angle)),
                    Y(gate.Y) - 11 + (int)(10 * MathF.Cos(angle)), 1, 1, blue);
            }
        }

        private void Mark(Point door, Color color)
        {
            int x = X(door.X) + Scale / 2, y = Y(door.Y) - 21;
            Block(x - 3, y, 7, 1, color);
            Block(x, y - 3, 1, 7, color);
            Block(x - 1, y - 1, 3, 3, Color.FloralWhite);
        }
    }

    private static Color[] Art(string name, int width, int height)
    {
        var info = new ProcessStartInfo("magick") { UseShellExecute = false, RedirectStandardOutput = true };
        info.ArgumentList.Add(Path.GetFullPath($"Assets/Backgrounds/Harbor/{name}.png"));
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
    private static void Save(Color[] pixels, int width, int height, string path)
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
