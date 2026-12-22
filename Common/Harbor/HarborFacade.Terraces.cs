using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    private static readonly Color Lime = new(255, 234, 194), Lip = new(255, 250, 218);
    private static readonly Color Mauve = new(166, 144, 176), Dusk = new(100, 91, 135);
    private static readonly Color Pine = new(68, 87, 74), Leaf = new(139, 152, 74);
    private static readonly Color Clay = new(198, 100, 61), Pink = new(210, 39, 110);
    internal static Color Joinery(int id) => id switch
    {
        1 or 5 or 11 => new(168, 54, 61),
        0 or 4 or 8 or 9 => new(33, 115, 132),
        _ => new(43, 83, 160)
    };

    // Shared paint for the occupied houses, the vaulted street and stair cheeks.
    // All coordinates are in texels (8 per tile). Only run while building a texture.
    private void Plaster(int x, int top, int end, Color sun, Color shade, int bevel = 3)
    {
        int h = end - top;
        if (h <= 0)
            return;
        Rect(x, top, 1, Math.Min(bevel, h), Lip);
        for (int y = bevel; y < h; y++)
        {
            float t = y / (float)h;
            Color c = Color.Lerp(sun, shade, t * (.55f + .45f * t));
            int grit = rng.Next(48);
            if (grit < 4)
                c = Color.Lerp(c, grit > 0 ? Lip : Dusk, .12f);
            Pixels[(top + y) * Width + x] = c;
        }
    }

    private HarborFacade(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new Color[width * height];
        rng = new Random(width);
    }

    // A plaster arcade spans two neighbours even when their doors sit on
    // different levels. The arch stays open onto the market stalls behind it.
    internal static HarborFacade Arcade(bool garden)
    {
        const int w = 320, h = HarborCity.Tier * 8;
        HarborFacade art = new(w, h);
        for (int x = 0; x < w; x++)
        {
            float dx = (x - w / 2f) / 125;
            int bottom = Math.Abs(dx) >= 1 ? h : 204 - (int)(124 * MathF.Sqrt(1 - dx * dx));
            float light = Math.Abs(dx) > 1.19f ? .24f : .05f;
            art.Plaster(x, 0, bottom, Color.Lerp(Lime, Mauve, light), Mauve);
            if (bottom < h)
            {
                art.Rect(x, bottom - 5, 1, 5, Lime);
                art.Rect(x, bottom, 1, 7, Dusk);
                art.Rect(x, bottom + 7, 1, 4, Mauve);
            }
        }
        if (garden)
        {
            art.ShutterWindow(66, 60, 17, 30, true);
            art.ShutterWindow(244, 53, 14, 23, false);
            art.LanternGlass(160, 63);
            art.Pot(17, h, false);
            for (int j = 0; j < 8; j++)
                art.Blossom(248 + 7 * j, 7 + j * j, 8, j > 1);
        }
        else
        {
            art.ShutterWindow(145, 53, 14, 23, false);
            art.ShutterWindow(174, 53, 14, 23, false);
            art.LanternGlass(44, 106);
            art.LanternGlass(276, 106);
            art.Laundry(70, 53);
        }
        return art;
    }

    internal static HarborFacade StairWall()
    {
        const int size = HarborCity.Tier * 8;
        HarborFacade art = new(size, size);
        for (int x = 0; x < size; x++)
        {
            int top = size - x - 1;
            // A solid foundation and a smaller walk-through vault below the upper landing.
            float dx = (x - 210) / 63f;
            int bottom = Math.Abs(dx) < 1 ? 232 - (int)(69 * MathF.Sqrt(1 - dx * dx)) : size;
            art.Plaster(x, top, bottom, Lime, new(195, 155, 160), 5);
            if (bottom < size)
            {
                art.Rect(x, bottom - 3, 1, 3, Lip);
                art.Rect(x, bottom, 1, 6, Dusk);
            }
        }
        art.ShutterWindow(222, 127, 17, 27, false);
        art.LanternGlass(170, 175);
        art.Pot(117, size, true);
        return art;
    }

    private void Courtyard()
    {
        int setback = (house.Radius / 3 - house.X % 11) * 8;
        int joint = door + (house.SideOnRight ? setback - 4 : 4 - setback);
        int low = eave - 16, high = eave - house.Crown * 8;
        Color chalk = Color.Lerp(Lime, id is 1 or 8 or 11 ? new Color(248, 162, 99) : Lip, .32f);
        for (int x = 0; x < Width; x++)
        {
            int rise = house.TerraceHeight(x / 8 - house.Radius);
            int y = eave - rise * 8;
            int edge = Math.Min(Math.Min(x, Width - 1 - x), Math.Abs(x - joint));
            if (edge < 10 && (rise > 2 || Math.Abs(x - joint) > 10))
                y += (10 - edge) * (10 - edge) / 13;
            float side = house.SideOnRight ? (x - right) / (float)(Width - right) : (left - x) / (float)left;
            float shade = Math.Clamp(side * .32f + .46f, .46f, .78f);
            if (side < 0)
                shade = Math.Min(.13f, .15f * x / Width);
            // Ochre light on the parapet, violet reflected light near the quay.
            Plaster(x, y, Height, Color.Lerp(chalk, Mauve, shade),
                Color.Lerp(new Color(226, 184, 167), Dusk, .1f + shade * .64f));
            // A raking shadow beneath the neighbouring roof return.
            if (rise == 2 && Math.Abs(x - joint) < 2 * (low - high))
            {
                int drop = low - high - Math.Abs(x - joint) / 2;
                for (int j = 3; j < drop; j++)
                {
                    int k = (y + j) * Width + x;
                    Pixels[k] = Color.Lerp(Pixels[k], Dusk, .27f);
                }
            }
            int baseY = Height - (side > 0 ? 7 : 6) - rng.Next(2);
            Rect(x, baseY, 1, Height - baseY, Color.Lerp(Mauve, Dusk, shade));
            Rect(x, baseY, 1, 1, Lime);
            if (side is >= 0 and < .04f)
                Rect(x, y + 3, 1, Height - y - 5, new(249, 217, 180));
        }
        int patio = house.SideOnRight ? joint / 2 : (joint + Width) / 2;
        int upper = house.SideOnRight ? (joint + Width) / 2 : joint / 2;
        if (id is 0 or 2 or 4 or 7 or 12)
            Pergola(patio, low);
        else if (id is 1 or 5 or 8 or 10)
            Laundry(patio, low);
        else
            Pot(patio, low, true);
        Pot(upper - 24, high, false);
        if (house.Crown >= 6)
            ShutterWindow(upper, high + 28, 11, 16, false);

        for (int floor = 0; floor < house.Floors; floor++)
        {
            int foot = Height - 23 - 96 * floor;
            foreach (int sign in new[] { -1, 1 })
            {
                int space = sign > 0 ? right - door : door - left;
                int n = space > 165 ? 2 : 1;
                for (int i = 0; i < n; i++)
                {
                    int x = door + sign * (41 + (2 * i + 1) * (space - 42) / (2 * n));
                    bool stall = floor == 0 && i == 0 && (id is 1 or 4 or 8 or 10) && sign == -1;
                    if (stall)
                        Shop(x, Height);
                    else
                        ShutterWindow(x, foot - rng.Next(7), rng.Next(15, 24), rng.Next(25, 39), (i + floor + id) % 3 != 0);
                }
            }
            if (floor > 0)
            {
                if (floor == house.Floors - 1 && id is 3 or 6 or 13)
                    Medallion(door, foot - 15, 25);
                else
                    ShutterWindow(door, foot, 24, 41, true);
            }
            int sx = house.SideOnRight ? (right + Width) / 2 : left / 2;
            ShutterWindow(sx, foot, house.Side * 2, 27, false);
        }

        // The portal is cut deep into the continuous wall. Only the moving
        // leaves are drawn at runtime, centred on the physical interaction tile.
        Arch(door - 1, Height, 29, 72, Lip);
        Arch(door, Height, 28, 71, new(230, 187, 149));
        Arch(door, Height, 26, 70, new(165, 120, 121));
        Arch(door + 3, Height, 22, 65, new(207, 146, 108));
        Rect(door - 20, Height - 44, 40, 44, Deep);
        Rect(door - 18, Height - 42, 36, 42, Ink);
        Rect(door - 20, Height - 44, 40, 2, Brass);
        LanternGlass(door, Height - 57);
        int vine = id % 2 == 0 ? -1 : 1;
        if (id is 4 or 8 or 10)
            vine = 1;
        int vase = door + vine * 43;
        Pot(vase, Height, true);
        if (id is not (5 or 9 or 11))
        {
            Line(vase, Height - 14, vase - vine * 6, Height - 72, Brass, 2);
            for (int j = 0; j < 8; j++)
                Blossom(vase - vine * j * 4, Height - 37 - Math.Min(j * 10, 37) + rng.Next(-4, 5), 10, true);
        }
        if (id is 0 or 2 or 3 or 5 or 6 or 7 or 12 or 13)
            Pot(door - vine * 38, Height, false);
    }

    private void Spill(int x, int y, int radius, float brightness)
    {
        for (int v = Math.Max(0, y - radius); v < Math.Min(Height, y + radius); v++)
        for (int u = Math.Max(0, x - radius); u < Math.Min(Width, x + radius); u++)
        {
            int k = v * Width + u;
            int d2 = (v - y) * (v - y) + (u - x) * (u - x);
            if (Pixels[k].A == 0 || d2 >= radius * radius)
                continue;
            float t = 1 - MathF.Sqrt(d2) / radius;
            Pixels[k] = Color.Lerp(Pixels[k], new Color(255, 202, 98), t * t * brightness);
        }
    }

    private void ShutterWindow(int x, int sill, int w, int h, bool shutters)
    {
        int y = sill - h, a = x - w / 2;
        bool lit = rng.Next(4) != 0;
        if (lit)
            Spill(x, y + h / 2, h + 18, .53f);
        Rect(a - 3, y - 3, w + 6, h + 6, Lime);
        Rect(a - 2, y - 2, w + 4, h + 4, Brass);
        Rect(a, y, w, h, Deep);
        Rect(a + 2, y + 3, w - 4, h - 4, lit ? new Color(250, 166, 89) : Iron);
        if (lit)
            Rect(a + 3, sill - h / 3, w - 6, h / 3 - 1, Sun);
        Rect(a + 2, y + 4, 2, h - 6, Sun);
        if (w > 13)
        {
            Rect(x - 1, y, 2, h, Deep);
            Rect(a, y + h / 3, w, 2, Deep);
        }
        if (shutters)
        {
            int wing = w / 3;
            for (int k = 0; k < 2; k++)
            {
                int ax = k == 0 ? a - wing - 2 : a + w + 2;
                Rect(ax, y, wing, h, Deep);
                Rect(ax + 1, y, wing - 2, h - 1, Joinery(id));
                for (int j = 3; j < h - 1; j += 4)
                    Rect(ax + 1, y + j, wing - 2, 1, Iron);
            }
        }
        Rect(a - 4, sill + 3, w + 11, 3, new(171, 129, 127));
        Rect(a - 5, sill + 2, w + 10, 2, Lip);
    }

    private void Shop(int x, int floor)
    {
        Rect(x - 30, floor - 49, 60, 43, Brass);
        Rect(x - 27, floor - 46, 54, 27, Deep);
        Rect(x - 26, floor - 45, 52, 24, Gold);
        for (int i = -2; i <= 2; i++)
        {
            int j = x + i * 10;
            Disc(j, floor - 23, 4, id == 1 ? Pink : Pine);
            Disc(j, floor - 25, 3, id == 1 ? Ivory : Leaf);
        }
        Rect(x - 31, floor - 20, 62, 3, Sun);
        for (int i = 0; i < 9; i++)
        {
            Color stripe = i % 2 == 0 ? Joinery(id) : Lime;
            Rect(x - 36 + i * 8, floor - 58, 8, 13, stripe);
            Disc(x - 32 + i * 8, floor - 46, 4, stripe);
        }
    }

    private void LanternGlass(int x, int y)
    {
        Spill(x, y, 44, .86f);
        Rect(x - 1, y - 12, 2, 8, Deep);
        Rect(x - 5, y - 5, 11, 11, Brass);
        Rect(x - 3, y - 4, 7, 9, Sun);
        Rect(x - 1, y - 2, 3, 6, Lip);
        Rect(x - 6, y - 6, 13, 2, Deep);
        Rect(x - 5, y + 5, 11, 2, Deep);
    }

    private void Pot(int x, int bottom, bool pink)
    {
        Rect(x - 7, bottom - 6, 14, 6, Brass);
        Disc(x, bottom - 9, 9, Brass);
        Disc(x - 2, bottom - 10, 7, Clay);
        Rect(x - 6, bottom - 13, 2, 9, Gold);
        Rect(x - 9, bottom - 17, 18, 4, Clay);
        Rect(x - 9, bottom - 17, 18, 1, Sun);
        Blossom(x, bottom - 22, 9, pink);
    }

    private void Blossom(int x, int y, int r, bool pink)
    {
        for (int k = 0; k < 32; k++)
        {
            int a = x + rng.Next(-r, r), b = y + rng.Next(-r, r);
            Disc(a + 2, b + 2, 3, k % 2 == 0 ? Pine : Leaf);
            if (pink && k >= 15)
            {
                Disc(a, b, 3, Pink);
                Disc(a - 1, b - 1, 2, new(253, 97, 147));
                Rect(a - 2, b - 2, 2, 1, Lip);
            }
        }
    }

    private void Pergola(int x, int y)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            Rect(x + 42 * i, y - 44, 4, 44, Brass);
            Line(x + 42 * i, y - 30, x + 29 * i, y - 42, Brass, 2);
        }
        Rect(x - 50, y - 44, 104, 5, Brass);
        Rect(x - 50, y - 44, 104, 1, Gold);
        for (int i = -4; i <= 4; i++)
            Blossom(x + i * 11, y - 43, 6, i < -1);
        Rect(x - 21, y - 11, 42, 3, Brass);
        Rect(x - 18, y - 9, 3, 9, Brass);
        Rect(x + 16, y - 9, 3, 9, Brass);
        LanternGlass(x + 7, y - 30);
    }

    private void Laundry(int x, int y)
    {
        Rect(x - 36, y - 30, 2, 30, Brass);
        Rect(x + 36, y - 30, 2, 30, Brass);
        for (int j = -36; j <= 36; j++)
        {
            int sag = y - 24 - j * j / 230;
            Rect(x + j, sag, 1, 1, Deep);
            int i = (j + 36) / 14;
            if ((j + 36) % 14 is > 1 and < 13 && i < 5)
                Rect(x + j, sag + 1, 1, 11 + i % 3 * 3, i == 1 ? Iron : i == 3 ? new(253, 171, 146) : Lip);
        }
    }
}
