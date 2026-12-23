using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

internal sealed class SteelPreview(int width, int height, int scale) : SteelScene
{
    private readonly Dictionary<Image, Color[]> cache = new();
    private readonly Color[] pixels = new Color[width * height];
    private Rectangle View => new(0, 0, width * 16 / scale, height * 16 / scale);
    private const int Noon = 25550, Late = 72375;

    internal static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        new Chart().Export(folder);
        const int width = 640 * Scale, height = (Top + 14) * Scale;
        Point camera = new(1550 * 16, (HarborMap.Ground - Top) * 16);
        var panorama = new SteelPreview(width, height, Scale);
        foreach (int tick in new[] { Noon, Late })
        {
            panorama.Exterior(camera, tick);
            panorama.Mooring(camera);
            HarborPreview.Save(panorama.pixels, width, height, Path.Combine(folder, tick == Noon ? "city-day.png" : "city-night.png"));
        }
        Cutaway(folder);
    }

    private sealed class Chart : SteelCanvas
    {
        private const int TopTile = 890, W = SteelMap.East - SteelMap.West, H = HarborMap.Floor - TopTile;
        internal Chart() : base(W * 2, H * 2) { }
        private static int X(int tile) => (tile - SteelMap.West) * 2;
        private static int Y(int tile) => (HarborMap.Floor - tile) * 2;
        internal void Export(string folder)
        {
            var map = HarborPreview.MapColors(SteelMap.West, TopTile, W, H);
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int tileX = x / 2 + SteelMap.West, tileY = y / 2 + TopTile;
                Color c = map[y / 2 * W + x / 2];
                if (StarTide.Submerged(new(tileX * 16, tileY * 16)))
                    c = new(40, 111, 154);
                Pixels[y * Width + x] = c;
            }
            const int navy = 0x152b47, light = 0xb4fcff, amber = 0xffce6d;
            Box(0, Height - 60, Width, 60, navy);
            Text(170, Height - 38, "04  STEEL SHUDDER", 3, light);
            Text(Width - 185, Height - 36, "WEST 1344   EAST 2368", 2, amber);
            void Pin(Point tile, string name, int color, int level)
            {
                int x = X(tile.X), y = Y(tile.Y), label = Height - level, w = name.Length * 12 + 12;
                Box(x, y, 2, label - y, navy);
                Box(x - w / 2, label, w, 29, navy);
                Text(x, label + 8, name, 2, color);
                Oval(x, y, 6, 6, navy);
                Oval(x, y, 4, 4, color);
            }
            string[] names = ["ARRIVALS", "MALL", "TOWER", "ARMORY", "TECH", "METRO", "DESSERT", "WOK"];
            for (int id = 20; id <= 27; id++)
                Pin(SteelRooms.Door(id), id + " " + names[id - 20], light, 107 + id % 2 * 47);
            Pin(SteelMap.Pier, "PIER", amber, 154);
            Pin(new(HarborShip.Mooring(4) / 16, HarborMap.Sea), "SHIP", amber, 107);
            Pin(new(HarborShip.Marker(4) / 16, HarborMap.Sea), "BUOY", amber, 154);
            Text(X(1724), 180, "RAIL 1020", 2, light);
            Text(X(1976), 180, "SKYWALK 1008", 2, light);
            Text(X(1850), 86, "STREET 1044", 2, amber);
            Text(X(1472), 78, "1424 TO 1520", 2, light);
            Text(X(2240), 78, "2288 TO 2192", 2, light);
            HarborPreview.Save(Pixels, Width, Height, Path.Combine(folder, "map.png"));
        }
    }

    private void Mooring(Point camera)
    {
        int ship = HarborShip.Mooring(4) - camera.X, sea = HarborMap.Sea * 16 - camera.Y;
        void Fill(int x, int y, int w, int h, Color c) =>
            Box(x / 2, y / 2, Math.Max(1, w / 2), Math.Max(1, h / 2), c.R << 16 | c.G << 8 | c.B);
        void Stroke(int x, int y, int a, int b, Color c, int size)
        {
            int steps = Math.Max(1, Math.Max(Math.Abs(a - x), Math.Abs(b - y)));
            for (int i = 0; i <= steps; i++)
                Fill(x + (a - x) * i / steps, y + (b - y) * i / steps, size, size, c);
        }
        HarborView.Gangplank(ship, sea, 4, 0, 1, Fill, Stroke);
        HarborView.DrawShip(ship, sea, 0, default, Fill, Stroke, (x, y, c) => Fill(x, y, 5, 5, c));
    }

    private static void Cutaway(string folder)
    {
        const int s = 12, w = 74 * s, h = 48 * s, gap = 12;
        const int width = w * 2 + gap * 3, height = h * 3 + gap * 4;
        var sheet = new Color[width * height];
        Array.Fill(sheet, new Color(11, 18, 35));
        var scene = new SteelPreview(w, h, s);
        for (int col = 0; col < 2; col++)
        {
            int id = col == 0 ? 21 : 26, tick = col == 0 ? Noon : Late;
            Point door = SteelRooms.Door(id);
            Point camera = new((door.X - 37) * 16, (door.Y - 41) * 16);
            for (int row = 0; row < 3; row++)
            {
                float reveal = row * .5f;
                if (row == 0)
                    scene.Exterior(camera, tick);
                else
                {
                    scene.Wall(id, camera, tick);
                    scene.Furniture(id);
                    scene.Opening(id, camera, tick, reveal);
                    scene.Surround(id, camera, scene.View, tick, reveal);
                }
                int at = 37 * s + s / 2, floor = 41 * s;
                scene.Box(at - 7, floor - 20, 14, 20, 0x101c31);
                scene.Box(at - 6, floor - 18, 12, 10, 0x1297a2);
                scene.Box(at - 7, floor - 31, 15, 15, 0x452030);
                scene.Box(at - 3, floor - 27, 12, 8, 0xffc381);
                scene.Box(at + 5, floor - 26, 2, 4, 0x191b30);
                scene.Box(at - 8, floor - 20, 16, 4, 0x71fff4);
                for (int j = 0; j < h; j++)
                    Array.Copy(scene.pixels, j * w, sheet, (gap + row * (h + gap) + j) * width + gap + col * (w + gap), w);
            }
        }
        HarborPreview.Save(sheet, width, height, Path.Combine(folder, "city-cutaway.png"));
    }

    internal static void Verify()
    {
        var scene = new SteelPreview(220, 90, 1);
        for (int id = 20; id <= 27; id++)
        {
            Point p = SteelRooms.Door(id);
            Point camera = new((p.X - 100) * 16, (p.Y - 63) * 16);
            foreach (float reveal in new[] { 0f, .5f, 1f })
            {
                Array.Fill(scene.pixels, Color.Magenta);
                scene.Surround(id, camera, scene.View, Late, reveal);
                for (int i = 0; i < scene.pixels.Length; i++)
                {
                    bool visible = SteelRooms.Hall(id).Contains(SteelRooms.Entry(id) + new Point(i % 220 - 100, i / 220 - 63));
                    if (visible != (scene.pixels[i] == Color.Magenta))
                        throw new InvalidOperationException($"Steel room mask {id}, sample {i}");
                }
                scene.Wall(id, camera, Noon);
                int sample = (63 - 8) * 220 + 100;
                Color interior = scene.pixels[sample];
                scene.Opening(id, camera, Noon, reveal);
                if (reveal == 1 && (interior == Color.Black || scene.pixels[sample] != interior))
                    throw new InvalidOperationException($"Opaque overlay after reveal {id}");
                if (Array.IndexOf(scene.pixels, Color.Magenta) >= 0)
                    throw new InvalidOperationException($"Unpainted room {id}");
            }
        }
    }

    private void Box(int x, int y, int w, int h, int rgb)
    {
        int l = Math.Max(0, x), r = Math.Min(width, x + w);
        if (r <= l)
            return;
        Color color = new(rgb >> 16, rgb >> 8 & 255, rgb & 255);
        for (int j = Math.Max(y, 0); j < Math.Min(height, y + h); j++)
            Array.Fill(pixels, color, j * width + l, r - l);
    }

    // Vanilla object sprites are absent from the SDK. Use the generated tile footprints.
    private void Furniture(int id)
    {
        Rectangle hall = SteelRooms.Hall(id);
        for (int x = hall.Left; x < hall.Right; x++)
        for (int y = hall.Top; y < hall.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile || !TileObjectData.IsTopLeft(x, y))
                continue;
            var data = TileObjectData.GetTileData(tile);
            if (data == null)
                continue;
            int u = (x - hall.Center.X + 37) * scale, v = (y - hall.Bottom + 41) * scale;
            int w = data.Width * scale, h = data.Height * scale;
            if (tile.TileType is TileID.PottedPlants1 or TileID.PottedPlants2)
            {
                Box(u, v + h - 13, w, 13, 0xbd5f50);
                for (int i = 0; i < w; i += 4)
                    Box(u + i, v + i % 7, 4, h - 13 - i % 7, i % 3 == 0 ? 0x1d7058 : 0x63b553);
                continue;
            }
            Box(u, v, w, 6, 0xffbb7b);
            Box(u + 2, v + 6, 4, h - 6, 0x693c3c);
            Box(u + w - 6, v + 6, 4, h - 6, 0x693c3c);
        }
    }

    private void Exterior(Point camera, int tick)
    {
        Array.Fill(pixels, new Color(21, 45, 77));
        Background(camera, View, tick, 1);
        Street(camera, View, tick, Color.White);
        for (int x = 0; x < width / scale; x++)
        for (int y = 0; y < height / scale; y++)
        {
            int tx = x + camera.X / 16, ty = y + camera.Y / 16;
            Tile tile = Main.tile[tx, ty];
            if (ty >= HarborMap.Sea)
                Box(x * scale, y * scale, scale, scale, ty == HarborMap.Sea ? 0x6aaad3 : 0x22496b);
            if (!tile.HasTile)
                continue;
            if (tile.TileType == TileID.Platforms)
            {
                for (int i = 0; i < scale; i++)
                {
                    int d = tile.Slope switch
                    {
                        SlopeType.SlopeDownRight => scale - 1 - i, SlopeType.SlopeDownLeft => i, _ => 0
                    };
                    Box(x * scale + i, y * scale + d, 1, 3, 0x8292a7);
                }
            }
            else
            {
                Box(x * scale, y * scale, scale, scale, ty == HarborMap.Ground ? 0xadbbcb : 0x27364a);
                Box(x * scale, y * scale, scale - 1, 1, ty == HarborMap.Ground ? 0xfbf4ce : 0x35465e);
            }
        }
    }

    protected override void Draw(Image image, Rectangle dest, Rectangle source, Color tint)
    {
        if (!cache.TryGetValue(image, out Color[] data))
            cache.Add(image, data = image.Render());
        int l = dest.X * scale / 16, t = dest.Y * scale / 16;
        int w = dest.Right * scale / 16 - l, h = dest.Bottom * scale / 16 - t;
        for (int y = Math.Max(0, t); y < Math.Min(height, t + h); y++)
        for (int x = Math.Max(0, l); x < Math.Min(width, l + w); x++)
        {
            int u = source.X + (2 * (x - l) + 1) * source.Width / (2 * w);
            int v = source.Y + (2 * (y - t) + 1) * source.Height / (2 * h);
            Color p = data[v * image.Width + u];
            ref Color back = ref pixels[y * width + x];
            int keep = 255 - p.A * tint.A / 255;
            back = new((p.R * tint.R + keep * back.R) / 255, (p.G * tint.G + keep * back.G) / 255,
                (p.B * tint.B + keep * back.B) / 255);
        }
    }
}
