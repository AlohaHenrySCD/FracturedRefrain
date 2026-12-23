using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

// One texel per two world pixels, matching Terraria's tile art. Build each elevation
// once, retaining the real hammerable walls, lights and platforms behind the paint.
internal sealed partial class HarborFacade
{
    private static readonly Color Ink = new(26, 27, 52), Deep = new(40, 43, 74), Shade = new(59, 62, 93);
    private static readonly Color Gold = new(212, 144, 75), Brass = new(138, 82, 59), Sun = new(255, 215, 127);
    private static readonly Color Ivory = new(255, 240, 186), Iron = new(92, 113, 147), Cyan = new(128, 230, 228);
    private static readonly Color[] Tiles = [
        new(61, 94, 127), new(176, 72, 53), new(61, 91, 119), new(59, 92, 134),
        new(36, 116, 119), new(185, 80, 56), new(72, 84, 115), new(36, 127, 139),
        new(47, 98, 128), new(87, 84, 163), new(170, 67, 42), new(158, 86, 63),
        new(35, 110, 145), new(31, 139, 150)];
    private readonly int id, left, right, eave, door;
    private readonly HarborCity.House house;
    private readonly Color tile, stone;
    private readonly Random rng;
    internal readonly int Width, Height;
    internal readonly Color[] Pixels;

    internal HarborFacade(int address)
    {
        id = address;
        house = HarborCity.Building(id);
        rng = new Random(7301 + id);
        tile = Tiles[id];
        stone = id switch
        {
            0 => new(200, 154, 100),
            5 or 8 => new(163, 94, 72),
            3 or 6 or 13 => new(166, 169, 176),
            11 => new(155, 81, 60),
            4 => new(83, 139, 147),
            1 or 10 => new(204, 151, 131),
            _ => new(164, 159, 166)
        };
        Width = (house.Radius * 2 + 1) * 8;
        eave = (house.Crown + 4) * 8;
        Height = eave + house.Floors * 96;
        Pixels = new Color[Width * Height];
        left = house.SideOnRight ? 0 : house.Side * 8;
        right = left + house.Front.Width * 8;
        door = Width / 2;
        if (HarborSystem.Terraced)
        {
            Courtyard();
            return;
        }
        Masonry();
        Roof();
        Windows();
        Porch();
    }

    private void Rect(int x, int y, int w, int h, Color color)
    {
        int start = Math.Max(0, x), count = Math.Min(Width, x + w) - start;
        if (count <= 0)
            return;
        for (int j = Math.Max(0, y); j < Math.Min(Height, y + h); j++)
            Array.Fill(Pixels, color, j * Width + start, count);
    }

    private void Line(int x, int y, int endX, int endY, Color c, int size = 1)
    {
        int n = Math.Max(1, Math.Max(Math.Abs(endX - x), Math.Abs(endY - y)));
        for (int i = 0; i <= n; i++)
            Rect(x + (endX - x) * i / n, y + (endY - y) * i / n, size, size, c);
    }

    private void Disc(int x, int y, int radius, Color color)
    {
        for (int i = -radius; i <= radius; i++)
        {
            int d = (int)Math.Sqrt(radius * radius - i * i);
            Rect(x - d, y + i, d * 2 + 1, 1, color);
        }
    }

    private void Arch(int x, int foot, int r, int h, Color color)
    {
        Disc(x, foot - h + r, r, color);
        Rect(x - r, foot - h + r, r * 2 + 1, h - r, color);
    }

    private void Masonry()
    {
        // A shallow side return. All receding lines meet the same eye level near the door.
        int joint = house.SideOnRight ? right : left, sign = house.SideOnRight ? 1 : -1;
        int depth = house.Side * 8;
        for (int y = eave; y < Height; y++)
        {
            float light = .14f + .30f * (y - eave) / (Height - eave);
            Color wash = Color.Lerp(stone, Deep, light);
            Rect(left, y, right - left, 1, wash);
            if (y % 6 == 0)
            {
                Rect(left, y, right - left, 1, Color.Lerp(wash, Deep, .2f));
                for (int x = left + y % 12 + 2; x < right - 14; x += 17)
                    Rect(x, y, 1, 6, Color.Lerp(wash, Deep, .18f));
            }
            for (int k = 0; k < Width / 16; k++)
                Rect(rng.Next(left, right - 3), y, rng.Next(1, 4), 1, Color.Lerp(wash, k % 2 == 0 ? Ivory : Ink, .08f));
        }
        for (int k = 0; k < depth; k++)
        {
            int x = joint + (sign > 0 ? k : -1 - k);
            Color shadow = Color.Lerp(stone, Ink, .55f + .26f * k / depth);
            Rect(x, eave, 1, Height - eave, shadow);
            for (int y = eave; y <= Height; y += 8)
            {
                int drop = (Height - 21 - y) * k / (depth * 11);
                Rect(x, y + drop, 1, 1, y % 96 == eave % 96 ? Gold : Color.Lerp(shadow, Ink, .4f));
                if ((y - eave) % 96 == 0)
                {
                    Rect(x, y + drop + 1, 1, 5, Deep);
                    Rect(x, y + drop + 6, 1, 1, Brass);
                }
            }
        }
        for (int f = 0; f < house.Floors; f++)
        {
            int y = Height - 96 * f;
            for (int k = 13; k <= depth - 8; k += 17)
            {
                int x = joint + sign * k, drop = (Height - y + 26) * k / (depth * 11);
                Arch(x, y - 24 + drop, 5, 37, Ink);
                Arch(x, y - 26 + drop, 3, 33, f % 2 == 0 ? Gold : Iron);
                Rect(x - 3, y - 46 + drop, 7, 2, Ink);
                Rect(x, y - 58 + drop, 1, 33, Ink);
            }
            Rect(left, y - 96, right - left, 11, Deep);
            Rect(left, y - 94, right - left, 2, Gold);
            Rect(left, y - 90, right - left, 1, Iron);
            Rect(left, y - 11, right - left, 11, Shade);
            Rect(left, y - 12, right - left, 2, Gold);
            Rect(left, y - 5, right - left, 5, Deep);
            foreach (int x in new[] { left, right - 10 })
            {
                Rect(x, y - 88, 10, 86, Deep);
                Rect(x + 2, y - 87, 6, 80, Color.Lerp(stone, Ivory, .25f));
                Rect(x + 6, y - 87, 2, 80, Iron);
                for (int j = y - 82; j < y - 8; j += 9)
                    Rect(x + 1, j, 8, 1, Shade);
                Rect(x, y - 87, 10, 4, Gold);
                Rect(x, y - 10, 10, 4, Gold);
            }
        }
        Rect(0, eave, 2, Height - eave, Ink);
        Rect(Width - 2, eave, 2, Height - eave, Ink);
    }

    private void Roof()
    {
        // Chimney pots, terracotta or slate courses, then the street-facing gables.
        int bay = (right - left) / house.Gables;
        int chimney = left + bay / 2 + (house.SideOnRight ? 1 : -1) * house.Side * 5;
        for (int j = 0; j < (id is 2 or 8 or 11 ? 2 : 1); j++)
        {
            int x = chimney + j * 20, y = 6 + j * 7;
            Rect(x - 7, y, 15, 52, Ink);
            Rect(x - 5, y, 8, 52, Brass);
            for (int k = 7; k < 52; k += 5)
                Rect(x - 5, y + k, 8, 1, Gold);
            Rect(x - 9, y, 19, 6, Deep);
            Rect(x - 9, y, 19, 2, Gold);
        }

        for (int x = 0; x < Width; x++)
        {
            int y0 = eave - (int)MathF.Round(house.RoofHeight((x + .5f) / 8) * 8) - 3;
            int baseY = eave + (Height - eave - 21) * Math.Max(0, Math.Max(left - x, x - right)) / (house.Side * 88);
            Color clay = Color.Lerp(tile, Ink, .12f + .24f * x / Width);
            Rect(x, y0 - 3, 1, baseY - y0 + 4, Ink);
            for (int y = y0; y < baseY; y++)
            {
                int row = (baseY - y) / 7, lap = (baseY - y) % 7;
                Color shingle = lap == 0 ? Color.Lerp(clay, Ink, .55f) :
                    lap == 1 ? Color.Lerp(clay, Cyan, .23f) : (x + 5 * (row % 2)) % 11 == 0 ?
                    Color.Lerp(clay, Ink, .3f) : clay;
                Rect(x, y, 1, 1, shingle);
            }
            Rect(x, y0 - 2, 1, 2, Iron);
            Rect(x, baseY - 5, 1, 7, Deep);
            Rect(x, baseY - 5, 1, 1, Cyan);
            Rect(x, baseY - 3, 1, 2, Gold);
        }
        for (int i = 0; i < house.Gables; i++)
        {
            int x = left + (2 * i + 1) * (right - left) / (2 * house.Gables);
            int y = eave - house.Crown * 8;
            Color plaster = Color.Lerp(stone, i % 2 == 0 ? Ivory : Brass, .18f);
            for (int k = 0; k < eave - y; k++)
            {
                int span = (bay - 4) * k / (2 * (eave - y));
                Rect(x - span, y + k, span * 2 + 1, 1, k % 7 == 1 ? Color.Lerp(plaster, Ink, .12f) : plaster);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Rect(x + sign * span - 4, y + k, 9, 1, Deep);
                    Rect(x + sign * span - 2, y + k, 3, 1, Gold);
                }
            }
            Rect(x - 2, y, 5, eave - y, Deep);
            Rect(x - bay / 2, eave - 7, bay, 7, Deep);
            Rect(x - bay / 2, eave - 6, bay, 2, Gold);
            if (id is 0 or 2 or 5 or 8 or 10 or 11)
            {
                // Half-timber bracing on the former warehouses.
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Line(x + sign * (bay / 2 - 9), eave - 8, x + sign * 16, eave - 11, Brass, 3);
                    Line(x + sign * (bay / 3), eave - 6, x + sign * 14, eave - house.Crown * 4, Deep, 3);
                }
            }
            if (id is 3 or 6 or 13)
                Medallion(x, eave - house.Crown * 3, Math.Min(37, bay / 6));
            else
            {
                int h = Math.Min(48, house.Crown * 4), bottom = eave - 13;
                Rect(x - 13, bottom - h, 27, h, Deep);
                Rect(x - 10, bottom - h + 3, 21, h - 5, i % 2 == 0 ? Sun : Cyan);
                Rect(x - 1, bottom - h, 3, h, Deep);
                Rect(x - 10, bottom - h / 2, 21, 2, Deep);
                Rect(x - 15, bottom - 2, 31, 3, Brass);
            }
            if (id is 3 or 6 or 12 or 13)
            {
                Rect(x - 1, y - 23, 3, 30, Gold);
                Disc(x, y - 24, 3, Sun);
                for (int k = 0; k < 22; k++)
                    Rect(x + k, y - 20 + k / 3, 1, 12 - k / 2, new(191, 66, 52));
            }
        }
    }

    private void Medallion(int x, int y, int r)
    {
        Disc(x, y, r + 3, Ink);
        Disc(x, y, r + 1, Gold);
        Disc(x, y, r - 1, Brass);
        Disc(x, y, r - 3, id == 3 ? Ivory : Deep);
        for (int i = 0; i < 12; i++)
        {
            float angle = MathHelper.TwoPi * i / 12;
            Disc(x + (int)((r - 5) * MathF.Cos(angle)), y + (int)((r - 5) * MathF.Sin(angle)), 1, id == 3 ? Ink : Sun);
        }
        if (id == 3)
        {
            Line(x, y, x - r / 3, y - r / 3, Deep, 3);
            Line(x, y, x + r / 2, y - r / 2, Ink, 2);
        }
        else
        {
            for (int k = -r / 2; k <= r / 2; k++)
            {
                int w = (r / 2 - Math.Abs(k)) / 3;
                Rect(x - w, y + k, w * 2 + 1, 1, Cyan);
                Rect(x + k, y - w, 1, w * 2 + 1, Sun);
            }
        }
        Disc(x, y, 2, Gold);
    }

    private void Windows()
    {
        for (int f = 0; f < house.Floors; f++)
        {
            int foot = Height - f * 96 - 20;
            for (int side = -1; side <= 1; side += 2)
            {
                int span = side == 1 ? right - door : door - left;
                int count = Math.Max(1, (span - 36) / 43);
                for (int i = 0; i < count; i++)
                {
                    int x = door + side * (29 + (2 * i + 1) * (span - 37) / (2 * count));
                    Window(x, foot, f);
                }
            }
            if (f != 0)
                Window(door, foot, f);
            if (f == 1 && id is 1 or 2 or 7 or 10 or 12)
            {
                Rect(left + 9, foot + 1, right - left - 18, 15, Shade);
                for (int post = left + 11; post < right - 10; post += 7)
                {
                    Rect(post, foot - 5, 2, 19, Ink);
                    Rect(post, foot + 3, 2, 4, Sun);
                }
                Rect(left + 9, foot - 5, right - left - 18, 2, Gold);
                Rect(left + 8, foot + 13, right - left - 16, 3, Deep);
            }
        }
    }

    private void Window(int x, int y, int level)
    {
        bool warm = rng.Next(6) != 0 && id != 6;
        int r = id == 4 ? 17 : 14;
        Color light = warm ? new(255, 195, 104) : new(94, 188, 209);
        bool sash = id is 0 or 5 or 8 or 10 or 11 || level > 0 && id is 2 or 7 or 12;
        if (sash)
        {
            r = 11;
            Rect(x - 14, y - 56, 29, 56, Deep);
            Rect(x - 11, y - 54, 23, 52, Ink);
            Rect(x - 9, y - 51, 19, 48, light);
            Rect(x - 17, y - 60, 35, 5, Color.Lerp(stone, Ivory, .65f));
            Rect(x - 18, y - 61, 37, 2, Deep);
            foreach (int wing in new[] { x - 20, x + 13 })
            {
                Rect(wing, y - 53, 8, 51, Deep);
                Rect(wing + 1, y - 51, 6, 47, tile);
                for (int i = y - 49; i < y - 4; i += 4)
                    Rect(wing + 1, i, 6, 1, Color.Lerp(tile, Ink, .47f));
                Rect(wing, y - 45, 8, 2, Ink);
                Rect(wing, y - 12, 8, 2, Ink);
            }
        }
        else
        {
            Arch(x + 2, y + 1, r + 5, 60, Color.Lerp(stone, Deep, .61f));
            Arch(x, y, r + 4, 60, Color.Lerp(stone, Ivory, .5f));
            Arch(x, y, r + 2, 58, Ink);
            Arch(x, y - 3, r - 2, 51, light);
        }
        for (int j = 0; j <= 34; j++)
            Rect(x - r + 2, y - 38 + j, r * 2 - 3, 1,
                Color.Lerp(light, warm ? Ivory : Cyan, j / 38f));
        Rect(x - r + 1, y - 38, r * 2 - 1, 3, Brass);
        Rect(x - r + 1, y - 21, r * 2 - 1, 2, Brass);
        if (sash)
            Rect(x - 1, y - 52, 2, 51, Deep);
        else
            for (int i = -1; i <= 1; i++)
            {
                Rect(x + i * 7 - 1, y - 38, 2, 37, Deep);
                Line(x, y - 37, x + i * 9, y - 52 + i * i * 4, Brass, 2);
            }
        Rect(x - r - 5, y - 1, 2 * r + 11, 5, Deep);
        Rect(x - r - 6, y - 2, 2 * r + 13, 2, Gold);
        if (id is 1 or 4 or 7 || level == 0 && id is 0 or 2)
        {
            for (int i = 0; i < 14; i++)
            {
                int stem = x + rng.Next(-r, r), top = y - rng.Next(4, 14);
                Line(stem, y - 2, stem + 2, top, new Color(34, 82, 83), 2);
                Disc(stem + 2, top, rng.Next(2, 4), i % 4 == 0 ? new(255, 145, 123) : new(64, 153, 115));
            }
        }
    }

    private void Porch()
    {
        int x = door, y = Height;
        Arch(x, y, 26, 71, Ink);
        Arch(x, y, 24, 69, Gold);
        Arch(x, y, 21, 66, Deep);
        Arch(x, y, 18, 62, Sun);
        Rect(x - 19, y - 43, 39, 43, Ink);
        for (int i = -2; i <= 2; i++)
            Line(x, y - 44, x + i * 7, y - 61 + i * i * 2, Brass, 2);
        for (int i = -1; i <= 1; i += 2)
        {
            int col = x + i * 22;
            Rect(col - 3, y - 43, 7, 43, Iron);
            Rect(col - 3, y - 42, 3, 41, Ivory);
            Rect(col - 4, y - 44, 9, 5, Gold);
            Rect(col - 4, y - 6, 9, 6, Brass);
            Rect(col - 5, y - 7, 11, 2, Sun);
        }
        if (id is 1 or 2 or 5 or 8 or 10)
        {
            for (int i = -6; i <= 6; i++)
            {
                Color c = i % 2 == 0 ? tile : Ivory;
                Rect(x + 9 * i - 4, y - 81, 9, 15, c);
                Disc(x + 9 * i, y - 66, 4, Color.Lerp(c, Ink, .19f));
                Rect(x + 9 * i - 4, y - 68, 9, 2, Gold);
            }
            Rect(x - 59, y - 83, 119, 3, Deep);
        }
        else
            Medallion(x, y - 73, 10);
    }
}
