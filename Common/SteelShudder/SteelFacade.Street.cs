using System;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed partial class SteelFacade
{
    private int Steel => Dye(0xd9f5f7, 0x667da2);
    private int Shade => Dye(0x285372, 0x11192e);
    private int LampColor => Dye(0xffe9a3, 0xffce69);

    private void Apartments(int center, int w, int h)
    {
        int x = center * 8 - w / 2;
        if (!Visible(x - 8, w + 16))
            return;
        var rng = new Random(center);
        int wall = center % 2 == 0 ? Dye(0xe9aa80, 0x83505a) : Dye(0xffe1b3, 0x634655);
        Box(x + 15, h, 36, 22, Shade);
        Box(x + 17, h + 3, 30, 18, Steel);
        Box(x + 63, h, 2, 46, Shade);
        Line(x + 39, h + 28, x + 88, h + 40, Shade, 2);
        Box(x, 0, w, h, wall);
        Box(x, 0, 21, h, Mix(wall, Shade, .58));
        Box(x + w - 7, 0, 5, h, Shade);
        Box(x - 4, h, w + 7, 5, Steel);
        for (int y = h - 59; y > 60; y -= 59)
        {
            Box(x + 23, y, w - 33, 53, Mix(wall, Shade, .5));
            Box(x, y - 6, w, 5, Shade);
            for (int u = x + 31; u < x + w - 38; u += 43)
            {
                bool lit = Night && rng.Next(3) != 0;
                Fade(u, y + 4, 33, 43, lit ? 0xf27841 : Shade, lit ? 0xffe4a1 : Dye(0xa3e5ed, 0x405985));
                Box(u + 13, y + 4, 2, 43, Shade);
                Box(u, y + 34, 33, 2, Shade);
                if (lit)
                {
                    Box(u + 19, y + 4, 8, 25, 0xb05d48);
                    Glow(u + 14, y + 26, 43, 0xff9638, .25f);
                }
                if (rng.Next(3) == 0)
                {
                    Box(u + 20, y + 30, 21, 14, Steel);
                    Oval(u + 27, y + 37, 5, 5, Shade);
                    Box(u + 34, y + 34, 5, 1, Shade);
                }
            }
            if (rng.Next(2) == 0)
            {
                Line(x + 25, y + 39, x + 123, y + 34, Shade);
                for (int u = 40; u < 114; u += 18)
                {
                    int cloth = new[] { 0xe65d55, 0x7bbaca, 0xffcc72, 0xf8ece6 }[rng.Next(4)];
                    Box(x + u, y + 18, 11, 18, cloth);
                    Box(x + u - 3, y + 28, 17, 7, cloth);
                }
            }
            Box(x + 17, y, w - 20, 4, Steel);
            Box(x + 20, y + 16, w - 27, 2, Shade);
            for (int u = 20; u < w - 8; u += 7)
                Box(x + u, y, 1, 16, Shade);
            if (rng.Next(3) != 0)
                Planter(x + 62, y, 48);
        }
    }

    private void Atrium(int center, int w, int h, string name)
    {
        int x = center * 8 - w / 2, mid = center * 8 + 4;
        if (!Visible(x - 16, w + 32))
            return;
        Fade(x, 0, w, h, Shade, Dye(0xa3edff, 0x224784));
        for (int y = 8; y < h - 30; y += 48)
        {
            for (int i = 0; i < 5; i++)
                Line(x + 5 + 79 * i, y, x + 35 + 79 * i, y + 41, Dye(0xbdecf3, 0x467fa6), 5);
            Box(x, y + 41, w, 4, Steel);
            Box(x, y + 38, w, 2, LampColor);
            for (int u = 4; u < w - 15; u += 21)
                Box(x + u, y, 2, 44, Steel);
        }
        for (int i = 0; i < 7; i++)
        {
            Box(x - 7, h - 26 + i * 5, w + 14, 4, Steel);
            Box(x - 7, h - 27 + i * 5, w + 14, 1, Shade);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            int at = mid + side * (w / 2 - 20);
            Line(at, 0, at - side * 56, h - 30, Steel, 10);
            Line(at, 0, at + side * 12, h - 30, Steel, 5);
            Planter(at, 0, 55);
        }
        int logo = center == 2026 ? mid - 49 : mid;
        Box(logo - 126, 129, 252, 51, Dye(0xf9faf2, 0x142d52));
        Text(logo, 144, name, 3, Dye(0x147a96, 0x9bfff9));
        for (int i = -3; i <= 3; i++)
            Box(mid + i * 48, 0, 4, 101, Steel);
        Box(mid - 164, 92, 328, 14, Steel);
        Box(mid - 164, 90, 328, 3, LampColor);
        Entrance(center == 2092 ? 20 : 21, center == 2092 ? "CUSTOMS" : "GALLERIA", 0x12597a);
    }

    private void Shop(int id, string name, int accent)
    {
        int mid = SteelRooms.Door(id).X * 8 + 4;
        int w = SteelRooms.Hall(id).Width * 8, x = mid - w / 2;
        if (!Visible(x - 15, w + 30))
            return;
        bool food = id >= 26;
        int trim = food ? 0xffb24d : Steel;
        Box(x, 0, w, 125, Shade);
        for (int u = 10; u < w - 40; u += 48)
        {
            Fade(x + u, 8, 42, 63, food ? 0x762e30 : Shade, food ? 0xffcb6b : Dye(0x7ecaeb, 0x508abe));
            for (int j = 0; j < 3; j++)
            {
                Box(x + u, 16 + j * 15, 42, 3, Shade);
                for (int k = 0; k < 4; k++)
                    Box(x + u + 4 + k * 9, 19 + j * 15, 6, 3 + (k + j * 3) % 8, k % 2 == 0 ? trim : accent);
            }
            Box(x + u, 67, 42, 3, 0xfff3c4);
        }
        Box(x - 6, 75, w + 12, 10, trim);
        Box(x + 5, 87, w - 10, 31, accent);
        Box(x, 121, w, 3, trim);
        Text(mid, 92, name, 3, 0xfff9da);
        if (food)
            for (int u = 0; u < w - 8; u += 10)
                Box(x + u, 71, 10, 13, u % 20 == 0 ? 0xfef1c3 : 0xe54236);
        for (int side = -1; side <= 1; side += 2)
        {
            int end = mid + side * (w / 2 - 12);
            Box(end - 6, 0, 13, 84, Dye(0xf6d6ad, 0x966269));
            Box(end + 3, 0, 5, 84, Shade);
            Box(end - 16, 0, 32, 9, Shade);
            if (food)
            {
                Lantern(mid + side * 59, 54);
                Lantern(mid + side * 94, 54);
            }
        }
        if (id == 25)
        {
            Box(mid - 160, 5, 71, 54, 0x17345a);
            Text(mid - 124, 32, "M4", 3, 0xfffaf0);
            Text(mid - 124, 14, "EXIT B", 1, LampColor);
        }
        Entrance(id, id switch { 27 => "NOODLES", 26 => "DESSERT", 25 => "LINE 4", 24 => "ROBOTICS", _ => "SUPPLY" }, accent);
        if (Night)
            Glow(mid, 95, 130, accent, .23f);
    }

    private void Entrance(int id, string name, int accent)
    {
        var door = SteelRooms.Door(id);
        int x = door.X * 8 + 4, y = (1044 - door.Y) * 8;
        Box(x - 30, y, 60, 67, Shade);
        Box(x - 28, y, 56, 63, Steel);
        Fade(x - 25, y, 50, 60, 0x1a364c, Dye(0x5698b9, 0xa56d54));
        Box(x - 1, y, 2, 58, Steel);
        for (int s = -1; s <= 1; s += 2)
        {
            Box(x + 6 * s - 1, y + 16, 2, 17, 0xffecae);
            Box(x + 21 * s, y + 1, 1, 48, 0xb7eaff);
        }
        Box(x - 40, y + 52, 80, 18, accent);
        Box(x - 40, y + 51, 80, 2, 0xffecac);
        Text(x, y + 58, name, 1, 0xffffff);
        if (Night)
            Glow(x, y + 43, 52, 0xffb351, .24f);
    }

    private void Bridge()
    {
        int l = SteelMap.WalkLeft * 8, r = SteelMap.WalkRight * 8, y = 36 * 8;
        if (!Visible(l, r - l))
            return;
        Box(l, y - 16, r - l, 16, Shade);
        Box(l, y - 8, r - l, 7, Steel);
        Box(l, y - 11, r - l, 2, 0x55ecff);
        for (int x = l; x < r; x += 40)
        {
            Fade(x, y, 40, 26, Dye(0x5e9cbc, 0x1e415b), Dye(0x99dae5, 0x457294));
            Box(x, y, 2, 29, Steel);
            Line(x + 2, y, x + 24, y + 25, Steel, 2);
            if ((x - l) % 160 == 0)
                Lamp(x + 8, y);
        }
        Box(l, y + 26, r - l, 3, Steel);
        for (int s = -1; s <= 1; s += 2)
        {
            int from = SteelMap.StairX(s, 0) * 8 + 4, to = SteelMap.StairX(s, 36) * 8 + 4;
            Line(from, -6, to, y - 6, Shade, 8);
            Line(from, 18, to, y + 18, Steel, 3);
            for (int i = 0; i <= 36; i += 3)
                Box(from + s * i * 8, i * 8, 2, 18, Steel);
            Line(from, 0, to, y, LampColor, 2);
        }
    }

    private void Rail()
    {
        int l = SteelMap.RailLeft * 8, r = SteelMap.RailRight * 8;
        if (!Visible(l, r - l))
            return;
        foreach (int x in new[] { 1637 * 8, 1656 * 8, 1707 * 8, 1777 * 8, 1800 * 8 })
        {
            Box(x - 15, 0, 31, 175, Dye(0xbcc8cb, 0x3f4c69));
            Box(x + 4, 0, 12, 175, Shade);
            for (int s = -1; s <= 1; s += 2)
                Line(x - 5, 132, x - 5 + s * 45, 173, Steel, 12);
            Box(x - 20, 0, 41, 13, Shade);
        }
        Fade(l, 164, r - l, 24, Shade, Steel);
        Box(l, 188, r - l, 4, Shade);
        Box(l, 165, r - l, 2, LampColor);
        for (int x = l; x < r; x += 96)
        {
            Box(x, 167, 2, 23, Shade);
            Box(x + 7, 162, 24, 3, 0xffecc0);
            if (Night)
                Glow(x + 18, 156, 42, 0xff9942, .42f);
        }
    }

    private void Train()
    {
        for (int x = 0; x < Width; x += 120)
        {
            Box(x + 11, 1, 94, 8, Shade);
            Box(x + 8, 45, 76, 6, Steel);
            Box(x + 2, 7, 116, 40, 0xe5f6f5);
            Box(x + 2, 10, 116, 5, 0xd83157);
            Box(x + 2, 20, 116, 21, 0x173457);
            for (int i = 7; i < 110; i += 19)
            {
                Box(x + i, 23, 15, 15, Dye(0x87c8df, 0xffdd91));
                if (i % 2 == 0)
                    Box(x + i + 6, 9, 2, 34, 0x46688d);
            }
        }
        Box(462, 22, 17, 19, 0x25365b);
        Box(469, 13, 10, 5, 0xfffabc);
    }
}
