using System;
using System.Collections.Generic;
using System.IO;
using Terraria.ObjectData;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.ShamanGrove.GroveArt;

internal static class GrovePreview
{
    internal static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        int left = Grove.Center - GroveArt.Half, top = HarborMap.Ground - Top;
        var map = HarborPreview.MapColors(Grove.West, top, Grove.East - Grove.West, Top + Depth);
        HarborPreview.Save(map, Grove.East - Grove.West, Top + Depth, Path.Combine(folder, "map.png"));
        var scene = new Preview(Width, Height, Scale);
        Point camera = new(left * 16, top * 16);
        scene.Sky(camera, GroveScene.Landscape(camera), 1);
        scene.Native(left, top, false);
        scene.Street(camera, new(0, 0, Width * 16 / Scale, Height * 16 / Scale));
        var pixels = scene.Pixels;
        var random = new Random(745);
        for (int x = left; x < left + Width / Scale; x++)
        for (int y = top; y < top + Height / Scale; y++)
        {
            Tile tile = Main.tile[x, y];
            Color soil = tile.TileType switch
            {
                TileID.LivingWood => tile.TileColor == PaintID.BrownPaint ? new(122, 63, 65) : new(78, 42, 55),
                TileID.Grass => new(116, 124, 55),
                TileID.Dirt => new(62, 34, 52),
                TileID.WoodBlock => new(113, 64, 53),
                _ => new(37, 22, 40)
            };
            int u = (x - left) * Scale, v = (y - top) * Scale;
            for (int j = 0; j < Scale; j++)
            for (int i = 0; i < Scale; i++)
            {
                int index = (v + j) * Width + u + i;
                ref Color p = ref pixels[index];
                if (y >= HarborMap.Sea && !Grove.Forest(x))
                    p = j == 0 && y == HarborMap.Sea ? new(107, 215, 232) : new(25, 47, 84);
                if (tile.LiquidAmount > 0 && Grove.IsCursedWater(new(x, y)))
                {
                    var span = Grove.WaterSpan(tile, i * 16 / Scale);
                    if (j * 16 / Scale >= span.Top && j * 16 / Scale < span.Bottom)
                        p = j == 0 && !GroveView.Waterline(x, y).IsEmpty ? new(106, 219, 169) :
                            Color.Lerp(p, new Color(52, 26, 72), .81f);
                }
                if (!tile.HasTile || HarborFixtures.GroveTiles.ContainsKey(tile.TileType))
                    continue;
                if (tile.TileType == TileID.Platforms)
                {
                    int offset = tile.Slope switch
                    {
                        SlopeType.SlopeDownRight => Scale - 1 - i,
                        SlopeType.SlopeDownLeft => i,
                        _ => 0
                    };
                    if (j >= offset && j <= offset + 2)
                        p = j == offset ? new(229, 152, 85) : new(110, 62, 47);
                }
                else
                    p = Color.Lerp(soil, new Color(14, 11, 28), random.NextSingle() * .32f);
            }
        }
        scene.Native(left, top, true);
        HarborPreview.Save(pixels, Width, Height, Path.Combine(folder, "grove.png"));
        Cutaway(folder);
    }

    internal static void CheckStreet()
    {
        var scene = new Preview(Width, Height, Scale);
        Point camera = new((Grove.Center - GroveArt.Half) * 16, (HarborMap.Ground - Top) * 16);
        Rectangle view = GroveScene.Landscape(camera);
        scene.Sky(camera, view, 1);
        scene.Street(camera, view);
        for (int col = 0; col < Width; col++)
        {
            int x = Grove.Center - GroveArt.Half + col / Scale;
            int floor = (Grove.Surface(x) - HarborMap.Ground + Top) * Scale;
            if (scene.Pixels[(floor - 1) * Width + col].A == 0)
                throw new InvalidDataException($"Empty street at {x}");
            for (int row = floor; row < Height; row++)
                if (scene.Pixels[row * Width + col].A != 0)
                    throw new InvalidDataException($"Buried exterior at {x}, {row}");
        }
        if (Grove.Mist(Grove.Fire.ToWorldCoordinates()) < .99f ||
            Grove.Mist(Grove.Fire.ToWorldCoordinates(8, 14 * 16)) != 0)
            throw new InvalidDataException("Landscape dimensions or underground mist");
    }

    // Paint over a sentinel background, as if an adjacent room filled the
    // viewport. At all stages only the actual playable tiles may survive.
    internal static void CheckSurround()
    {
        const int w = 256, h = 120;
        var scene = new Preview(w, h, 1);
        for (int id = HarborMap.Count; id < Grove.Secret; id++)
        {
            var house = Grove.Building(id);
            const int x = 133, y = 88;
            Point camera = new((house.Door.X - x) * 16, (house.Floor - y) * 16);
            Rectangle facade = GroveFacade.Bounds(id, camera);
            if (facade.Center.X != x * 16 + 8 || facade.Top + GroveFacade.Top * 16 != y * 16)
                throw new InvalidDataException($"Unaligned threshold {id}");
            foreach (float reveal in new[] { 0f, .5f, 1f })
            {
                Array.Fill(scene.Pixels, Color.Magenta);
                scene.Surround(id, camera, new(0, 0, w * 16, h * 16), reveal);
                for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    bool open = Math.Abs(i - x) <= house.Span / 2 && j < y && j >= y - house.Ceiling(i - x);
                    if (open != (scene.Pixels[j * w + i] == Color.Magenta))
                        throw new InvalidDataException($"Bad cutaway mask {id} at {i},{j}, reveal {reveal}");
                }
            }
        }
    }

    private static void Cutaway(string folder)
    {
        const int scale = 12, w = 90 * scale, h = 49 * scale, gap = 12;
        const int width = w * 2 + 3 * gap, height = h * 3 + 4 * gap;
        var sheet = new Color[width * height];
        Array.Fill(sheet, new Color(15, 16, 29));
        var scene = new Preview(w, h, scale);
        for (int col = 0; col < 2; col++)
        {
            int id = 15 - col;
            Point door = Grove.Door(id);
            Point camera = new((door.X - 32) * 16, (door.Y - 42) * 16);
            Rectangle view = new(0, 0, w * 16 / scale, h * 16 / scale);
            Rectangle room = Grove.Interior(id);
            WorldGen.RangeFrame(room.Left, room.Top, room.Right, room.Bottom);
            for (int row = 0; row < 3; row++)
            {
                float reveal = row * .5f;
                Array.Fill(scene.Pixels, Color.Magenta);
                if (row == 0)
                {
                    scene.Sky(camera, GroveScene.Landscape(camera), 1);
                    scene.Native(camera.X / 16, camera.Y / 16, false);
                    scene.Street(camera, view);
                    scene.Ground(camera);
                    scene.Native(camera.X / 16, camera.Y / 16, true);
                }
                else
                {
                    var entry = Grove.Entry(id);
                    scene.Native(entry.X - 32, entry.Y - 42, false);
                    scene.Furniture(id);
                    scene.Native(entry.X - 32, entry.Y - 42, true);
                    scene.Opening(id, camera, reveal);
                    scene.Surround(id, camera, view, reveal);
                }
                scene.Visitor();
                for (int y = 0; y < h; y++)
                    Array.Copy(scene.Pixels, y * w, sheet,
                        (gap + row * (h + gap) + y) * width + gap + col * (w + gap), w);
            }
        }
        HarborPreview.Save(sheet, width, height, Path.Combine(folder, "grove-cutaway.png"));
    }

    private sealed class Preview(int width, int height, int scale) : GroveScene
    {
        private readonly Dictionary<Image, Color[]> cache = new();
        internal readonly Color[] Pixels = new Color[width * height];
        protected override void Draw(Image image, Rectangle dest, Rectangle source, Color tint)
        {
            if (image.Width > 2048 || image.Height > 2048)
                throw new InvalidDataException($"Oversized layer {image}");
            if (!cache.TryGetValue(image, out Color[] pixels))
                cache.Add(image, pixels = image.Render(ReadWall));
            int left = dest.Left * scale / 16, top = dest.Top * scale / 16;
            int w = dest.Right * scale / 16 - left, h = dest.Bottom * scale / 16 - top;
            for (int y = Math.Max(top, 0); y < Math.Min(top + h, height); y++)
            for (int x = Math.Max(left, 0); x < Math.Min(left + w, width); x++)
            {
                int u = source.X + (2 * (x - left) + 1) * source.Width / (2 * w);
                int v = source.Y + (2 * (y - top) + 1) * source.Height / (2 * h);
                Color p = pixels[v * image.Width + u];
                if (p.A == 0)
                    continue;
                ref Color back = ref Pixels[y * width + x];
                int remain = 255 - p.A * tint.A / 255;
                back = new Color((back.R * remain + p.R * tint.R) / 255,
                    (back.G * remain + p.G * tint.G) / 255, (back.B * remain + p.B * tint.B) / 255);
            }
        }

        // The pixel mask test has no PNG decoder dependency.
        private Color[] ReadWall(ushort type) => scale == 1 ? new Color[468 * 180] :
            Atlas(WallLoader.GetWall(type).Name, 468, 180);

        private static readonly Dictionary<string, Color[]> Textures = new();

        private static Color[] Atlas(string name, int w, int h)
        {
            if (!Textures.TryGetValue(name, out var pixels))
                Textures.Add(name, pixels = HarborPreview.ReadPng(Path.Combine(AppContext.BaseDirectory,
                    "Grove", name + ".png"), w, h));
            return pixels;
        }

        internal void Native(int left, int top, bool objects)
        {
            for (int y = 0; y < height / scale; y++)
            for (int x = 0; x < width / scale; x++)
            {
                Tile t = Main.tile[left + x, top + y];
                int u, v, stride, offset = 0;
                Color[] pixels;
                if (objects)
                {
                    if (!t.HasTile || !HarborFixtures.GroveTiles.ContainsKey(t.TileType))
                        continue;
                    var data = TileObjectData.GetTileData(t.TileType, 0);
                    stride = data == null ? 288 : data.CoordinateFullWidth * data.StyleMultiplier;
                    pixels = Atlas(TileLoader.GetTile(t.TileType).Name, stride, data?.CoordinateFullHeight ?? 270);
                    int w = 16, h = 16;
                    short frameX = t.TileFrameX, frameY = t.TileFrameY;
                    TileLoader.GetTile(t.TileType).SetDrawPositions(left + x, top + y, ref w, ref offset, ref h,
                        ref frameX, ref frameY);
                    u = frameX;
                    v = frameY;
                }
                else
                {
                    if (WallLoader.GetWall(t.WallType) is not GroveWall wall)
                        continue;
                    Framing.WallFrame(left + x, top + y);
                    stride = 468;
                    pixels = Atlas(wall.Name, stride, 180);
                    u = t.WallFrameX + 8;
                    v = t.WallFrameY + 8;
                }
                for (int j = 0; j < scale; j++)
                for (int i = 0; i < scale; i++)
                {
                    var c = pixels[(v + j * 16 / scale) * stride + u + i * 16 / scale];
                    int row = y * scale + j + (int)Math.Round(offset * scale / 16.0);
                    if (c.A > 0 && (uint)row < height)
                        Pixels[row * width + x * scale + i] = c;
                }
            }
        }

        private void Box(int x, int y, int w, int h, int rgb)
        {
            Color c = new(rgb >> 16, rgb >> 8 & 255, rgb & 255);
            for (int j = 0; j < h; j++)
                Array.Fill(Pixels, c, (y + j) * width + x, w);
        }

        // A scale figure and threshold marker stay on the very same pixels in each panel.
        internal void Visitor()
        {
            int x = 32 * scale + scale / 2, y = 42 * scale;
            Box(x - 16, y, 32, 2, 0x8be3e3);
            Box(x - 8, y - 22, 16, 20, 0x1d1526);
            Box(x - 7, y - 6, 5, 6, 0x302237);
            Box(x + 2, y - 6, 6, 6, 0x302237);
            Box(x - 5, y - 18, 10, 10, 0x278793);
            Box(x - 7, y - 30, 14, 14, 0x181523);
            Box(x - 5, y - 27, 13, 8, 0xffc08a);
            Box(x + 4, y - 26, 2, 4, 0x24192c);
            Box(x - 6, y - 29, 15, 4, 0x613134);
            Box(x - 7, y - 26, 6, 7, 0x3b1d2a);
            Box(x - 8, y - 19, 16, 4, 0x6ce0d4);
            Box(x - 13, y - 17, 8, 4, 0x3da6b5);
            for (int i = -6; i <= 6; i++)
                Box(x - 6 + Math.Abs(i), y - 61 + i, 13 - 2 * Math.Abs(i), 1, 0x8df8ff);
            Box(x - 1, y - 70, 3, 19, 0xd8ffff);
        }

        // No vanilla sprite atlas in the offline SDK. Sample real tile objects,
        // dimensions and frames, with a small pixel rendition of each material.
        internal void Furniture(int id)
        {
            Rectangle room = Grove.Interior(id);
            Point entry = Grove.Entry(id);
            for (int i = room.Left; i < room.Right; i++)
            for (int j = room.Top; j < room.Bottom; j++)
            {
                Tile tile = Main.tile[i, j];
                if (!tile.HasTile || tile.TileType == TileID.LivingWood || HarborFixtures.GroveTiles.ContainsKey(tile.TileType))
                    continue;
                int x = (i - entry.X + 32) * scale, y = (j - entry.Y + 42) * scale;
                if (tile.TileType == TileID.Torches)
                {
                    Box(x + 4, y + 2, 4, 10, 0x44212d);
                    Box(x + 2, y - 2, 8, 8, 0xff912e);
                    Box(x + 4, y - 4, 4, 8, 0xfff4b2);
                    continue;
                }
                var data = TileObjectData.GetTileData(tile);
                if (data == null || !TileObjectData.IsTopLeft(i, j))
                    continue;
                int w = data.Width * scale, h = data.Height * scale;
                const int dark = 0x291928, wood = 0xa45335, edge = 0xf3a358;
                switch (tile.TileType)
                {
                    case TileID.Bookcases:
                        Box(x, y, w, h, dark);
                        for (int k = 1; k <= 3; k++)
                        {
                            int shelf = y + k * h / 3;
                            for (int b = 4; b < w - 4; b += 4)
                                Box(x + b, shelf - 13 + b % 3, 3, 10 - b % 3, ((b + k) % 3) switch
                                { 0 => 0x457070, 1 => 0xbf543f, _ => 0xd39444 });
                            Box(x, shelf - 4, w, 3, wood);
                            Box(x, shelf - 4, w, 1, edge);
                        }
                        break;
                    case TileID.Fireplace:
                        Box(x, y, w, h, dark);
                        Box(x, y, w, 4, edge);
                        for (int k = 0; k < 6; k++)
                        {
                            int flame = 6 + (k * 7) % 11;
                            Box(x + 5 + k * 4, y + h - flame, 5, flame, 0xff6723);
                            Box(x + 5 + k * 4, y + h - flame / 2, 4, flame / 2, 0xffdc56);
                        }
                        break;
                    case TileID.PottedPlants1:
                    case TileID.PottedPlants2:
                    case TileID.ClayPot:
                        if (tile.TileType != TileID.ClayPot)
                            for (int k = 0; k < 5; k++)
                            {
                                int u = x + w / 2 + (k - 2) * 4;
                                Box(u, y + k % 3 * 3, 4, h - 10 - k % 3 * 3, 0x628347);
                                Box(u - 2, y + k % 3 * 3, 7, 5, 0xb2bd59);
                            }
                        Box(x + 3, y + h - 11, w - 6, 11, wood);
                        Box(x + 1, y + h - 11, w - 2, 3, edge);
                        break;
                    default:
                        Box(x + 2, y + 4, 4, h - 4, dark);
                        Box(x + w - 6, y + 4, 4, h - 4, dark);
                        if (tile.TileType == TileID.Chairs)
                            Box(x + (tile.TileFrameX == 0 ? w - 4 : 0), y, 4, h, wood);
                        int top = y + (tile.TileType == TileID.Chairs ? h / 2 : 0);
                        Box(x, top, w, 7, tile.TileType == TileID.CookingPots ? dark : wood);
                        Box(x, top, w, 2, edge);
                        break;
                }
            }
        }
    }
}
