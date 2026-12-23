using System;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed partial class SteelFacade
{
    private void LoadingBay(int x)
    {
        if (!Visible(x - 84, 168))
            return;
        Box(x - 84, 0, 168, 104, Shade);
        for (int i = 0; i < 15; i++)
        {
            Box(x - 73, 5 + i * 5, 146, 4, Dye(0x648399, 0x364767));
            Box(x - 73, 8 + i * 5, 146, 1, Steel);
        }
        Box(x - 77, 80, 154, 4, LampColor);
        Text(x, 88, "LOADING  06", 1, LampColor);
        for (int i = 0; i < 3; i++)
        {
            int u = x + 12 + i % 2 * 28, y = 9 + i / 2 * 24;
            Box(u, y, 26, 23, 0x955432);
            Box(u + 1, y + 1, 24, 21, 0xcb8756);
            Box(u + 9, y + 1, 5, 21, 0xe8b380);
            Box(u + 3, y + 8, 8, 5, 0xffe5b5);
        }
    }

    private void Plaza(int x)
    {
        if (!Visible(x - 196, 392))
            return;
        Fade(x - 190, 0, 380, 93, Shade, Dye(0x74bbd8, 0x294177));
        Box(x - 196, 93, 392, 11, Steel);
        Box(x - 196, 90, 392, 3, LampColor);
        for (int k = -7; k <= 7; k++)
        {
            Box(x + k * 25, 0, 2, 90, Steel);
            if (k % 2 == 0)
                Box(x + k * 25 - 2, 0, 6, 90, Shade);
        }
        Text(x, 61, "FUTIAN  SQUARE", 2, 0xeaffff);
        // Backlit water jets on the plaza wall leave the playing plane unobstructed.
        Box(x - 104, 0, 208, 11, Dye(0x568796, 0x334b77));
        Box(x - 106, 10, 212, 4, Steel);
        for (int i = -7; i <= 7; i++)
        {
            int u = x + i * 13, height = 37 - Math.Abs(i) * 4;
            int water = i % 2 == 0 ? 0x8cfcff : 0x43c8ea;
            for (int j = -7; j <= 7; j++)
                Box(u + j, 14 + height - height * j * j / 49, 2, 4, water);
            if (Night)
                Glow(u, 20, 22, water, .39f);
        }
        Planter(x - 150, 0, 67);
        Planter(x + 150, 0, 67);
    }

    private void Garland(int x, int w, int y)
    {
        if (!Visible(x - 20, w + 40))
            return;
        for (int j = 0; j <= w; j++)
        {
            int v = y - (int)(18 * Math.Sin(Math.PI * j / w));
            Box(x + j, v, 1, 2, Shade);
            if (j % 16 != 8)
                continue;
            int lamp = j % 32 == 8 ? 0xffb55b : 0xff6353;
            Box(x + j, v - 4, 2, 4, Shade);
            Oval(x + j, v - 6, 3, 4, lamp);
            Box(x + j, v - 8, 2, 3, 0xfff9bc);
            if (Night)
                Glow(x + j, v - 6, 15, lamp, .57f);
        }
    }

    private void Lamp(int x, int y)
    {
        Box(x - 3, y, 7, 8, Shade);
        Box(x - 1, y, 3, 70, Shade);
        Line(x, y + 61, x + 11, y + 72, Shade, 3);
        Box(x + 9, y + 71, 22, 4, Steel);
        Box(x + 11, y + 69, 18, 2, LampColor);
        if (Night)
            Glow(x + 19, y + 66, 54, 0xffc75e, .5f);
    }

    private void Planter(int x, int y, int w)
    {
        if (!Visible(x - w, 2 * w))
            return;
        var rng = new Random(x + y);
        Box(x - w / 2, y, w, 8, Dye(0xbd604c, 0x603448));
        Box(x - w / 2, y + 6, w, 2, Steel);
        for (int i = 0; i < w; i++)
        {
            int u = x - w / 2 + rng.Next(w), v = y + rng.Next(7, 16);
            Oval(u, v, 4, 3, Dye(0x13614a, 0x123a39));
            Box(u - 2, v + 2, 4, 2, Dye(0x78bc41, 0x488458));
        }
        for (int i = 0; i < w; i++)
        {
            int u = x - w / 2 + rng.Next(w), v = y + 13 + rng.Next(-3, 5) + (int)(4 * Math.Sin(u * .4));
            Oval(u, v, 2, 2, i % 2 == 0 ? 0xdf277c : 0xfc5995);
            Box(u, v + 1, 2, 1, 0xffb3af);
        }
    }

    private void Palm(int x, int y, int h)
    {
        if (!Visible(x - 92, 184))
            return;
        int root = x, bend = (x / 8 % 5 - 2) * 6;
        for (int j = 0; j < h; j++)
        {
            x = root + (int)(bend * Math.Sin(j * 1.57 / h));
            Box(x - 4, y + j, 9, 1, j % 5 == 0 ? Shade : Dye(0x986853, 0x473547));
            Box(x - 4, y + j, 3, 1, Dye(0xd5aa67, 0x986453));
        }
        var rng = new Random(root);
        for (int i = 0; i < 17; i++)
        {
            int dx = (i % 2 == 0 ? -1 : 1) * rng.Next(20, 74), dy = rng.Next(-43, 39);
            int c = Mix(Dye(0x0b5540, 0x093039), Dye(0x97ce41, 0x359477), i / 17f);
            for (int j = 0; j <= 32; j++)
            {
                double t = j / 32.0;
                int u = x + dx * j / 32, v = y + h + (int)(dy * t + Math.Sin(t * Math.PI) * 25);
                Line(u, v, u + dx / 10, v - rng.Next(6, 17), c, 2);
                Box(u, v, 3, 2, Mix(c, 0xd2df70, .28));
            }
        }
        Planter(root, y, 46);
    }

    private void Lantern(int x, int y)
    {
        Box(x, y - 18, 2, 39, 0xb6362f);
        Oval(x, y, 9, 12, 0xf33627);
        Oval(x, y, 5, 11, 0xff8030);
        Box(x - 5, y + 11, 11, 2, 0xffd560);
        Box(x - 5, y - 12, 11, 2, 0xffd560);
        Glow(x, y, 27, 0xffac32, Night ? .58f : .21f);
    }

    private void Kiosk(int x, int y)
    {
        Box(x - 44, y, 88, 22, 0xbf312c);
        Box(x - 47, y + 21, 94, 4, Steel);
        Text(x, y + 7, "CHOW FUN", 1, 0xfff498);
        for (int i = -4; i < 5; i++)
        {
            Box(x + i * 11 - 5, y + 50, 11, 9, i % 2 == 0 ? 0xffd875 : 0xdf392b);
            Oval(x + i * 11, y + 50, 5, 4, i % 2 == 0 ? 0xffd875 : 0xdf392b);
            Oval(x + i * 8, y + 26, 4, 2, i % 2 == 0 ? 0xffda78 : 0x61a451);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            Box(x + s * 41, y + 20, 2, 35, Shade);
            Lantern(x + s * 51, y + 34);
            Box(x + s * 64 - 7, y + 9, 15, 4, 0xff352d);
            Box(x + s * 64 - 6, y, 3, 9, 0xc12524);
            Box(x + s * 64 + 4, y, 3, 9, 0xc12524);
        }
        Oval(x, y + 30, 15, 5, Shade);
        Line(x + 5, y + 30, x + 24, y + 39, Steel, 2);
    }

    private void Bus(int x, int y)
    {
        if (!Visible(x - 96, 192))
            return;
        Box(x - 89, y + 9, 178, 45, 0xe6f3e9);
        Box(x - 82, y + 54, 142, 5, Steel);
        Box(x - 89, y + 9, 178, 15, 0x009887);
        Box(x - 89, y + 25, 178, 26, 0x132948);
        for (int i = -82; i < 78; i += 21)
        {
            Fade(x + i, y + 28, 17, 20, Shade, Dye(0x8cd8f2, 0xffd882));
            if (i is -61 or 23)
                Box(x + i, y + 10, 17, 19, Shade);
        }
        Box(x + 67, y + 24, 22, 25, 0x142e47);
        Text(x + 77, y + 37, "B4", 1, LampColor);
        Box(x + 79, y + 14, 10, 5, 0xfff7cc);
        for (int s = -1; s <= 1; s += 2)
        {
            Oval(x + 52 * s, y + 10, 10, 10, 0x101b30);
            Oval(x + 52 * s, y + 10, 5, 5, Steel);
        }
        Box(x - 96, y, 3, 67, Shade);
        Box(x - 108, y + 50, 26, 16, 0x0b736b);
        Text(x - 95, y + 55, "BUS", 1, 0xf6f9df);
    }

    private void Interior(int id)
    {
        int mid = Width / 2;
        int accent = id switch
        {
            20 => 0x206295, 21 => 0xd55170, 22 => 0x226382, 23 => 0x425c43, 24 => 0x017caa,
            25 => 0x008874, 26 => 0xb5372c, _ => 0xd85f26
        };
        string name = id switch
        {
            20 => "CITY SERVICES", 21 => "HOME   STYLE", 22 => "CAMERA LAB", 23 => "AMMUNITION",
            24 => "ROBOTICS", 25 => "LINE  4", 26 => "SWEET SOUP", _ => "WOK  88"
        };
        int wall = id >= 26 ? 0xffcc89 : 0xe4e7db;
        Fade(0, 0, Width, Height, Mix(wall, accent, .48), wall);
        // A two-storey glazed light well with skyline, sun blades and pendant lamps.
        Fade(8, 131, Width - 16, 148, Dye(0xd4f5fa, 0x7f5483), Dye(0x54b8ec, 0x121c48));
        var rng = new Random(id);
        for (int x = 10; x < Width - 25; x += 22)
        {
            int h = rng.Next(24, 112);
            Box(x, 131, 19, h, Dye(0x77b4d0, 0x183463));
            for (int y = 135; y < 125 + h; y += 6)
                Box(x + 3, y, 11, 2, Night && rng.Next(3) == 0 ? LampColor : Dye(0xb6e2eb, 0x3d5074));
        }
        for (int x = 0; x < Width; x += 32)
        {
            Box(x, 131, 3, 149, Steel);
            Line(x, 155, x + 25, 198, Dye(0xebfcff, 0x40517e), 2);
        }
        for (int x = 0; x < Width; x += 64)
        {
            Box(x + 31, 185, 2, 103, Shade);
            Oval(x + 32, 183, 14, 7, accent);
            Box(x + 19, 180, 26, 3, 0xfff3bd);
            Glow(x + 32, 176, 37, 0xffd479, .45f);
        }
        Box(0, 277, Width, 11, Shade);
        Box(0, 124, Width, 8, Shade);
        Box(0, 91, Width, 33, accent);
        Text(mid, 97, name, 3, 0xfff7ce);
        Box(0, 88, Width, 3, 0xfffccc);
        Box(0, 0, Width, 6, Shade);
        Box(mid - 28, 0, 56, 72, Shade);
        Fade(mid - 25, 0, 50, 67, 0x244057, Dye(0x7fc6d5, 0x5d718b));
        Box(mid, 0, 2, 58, Steel);
        Box(mid - 19, 59, 38, 13, 0x058773);
        Text(mid, 62, "EXIT", 1, 0xffffff);
        for (int s = -1; s <= 1; s += 2)
        {
            int cx = mid + s * 95;
            Box(cx - 52, 29, 104, 52, Shade);
            Box(cx - 50, 31, 100, 48, id >= 26 ? 0x773931 : 0x203954);
            if (id is 20 or 25)
            {
                Text(cx, 66, id == 20 ? s < 0 ? "CITY NOTICE" : "INFORMATION" :
                    s < 0 ? "FUTIAN" : "NORTHBOUND", 1, LampColor);
                for (int k = 0; k < 3; k++)
                {
                    int y = 39 + k * 9;
                    Box(cx - 42, y, 83 - k * 7, 2, id == 25 ? 0x4be5c1 : 0xacdafb);
                    for (int u = -38; u <= 33; u += 16)
                        Oval(cx + u, y, 2, 2, 0xffffff);
                }
            }
            else if (id == 24)
            {
                Line(cx - 30, 35, cx - 15, 65, 0xffc736, 7);
                Line(cx - 15, 65, cx + 19, 54, 0xffc736, 7);
                Oval(cx - 12, 67, 6, 6, Steel);
                Line(cx + 22, 57, cx + 22, 45, Steel, 4);
                Line(cx + 16, 40, cx + 22, 46, Steel, 2);
                Line(cx + 30, 40, cx + 22, 46, Steel, 2);
            }
            else
                for (int j = 0; j < 2; j++)
                {
                    int y = 35 + j * 21;
                    Box(cx - 46, y, 92, 2, Steel);
                    for (int u = cx - 35; u <= cx + 35; u += 23)
                    {
                        if (id == 21)
                        {
                            Box(u - 6, y + 3, 12, 14, j == 0 ? 0xffb760 : 0xf56b97);
                            Box(u - 9, y + 11, 18, 5, j == 0 ? 0xffb760 : 0xf56b97);
                        }
                        if (id == 22)
                        {
                            Box(u - 9, y + 4, 18, 12, Steel);
                            Oval(u, y + 10, 6, 6, 0x122533);
                            Oval(u, y + 10, 3, 3, 0x3595ab);
                        }
                        if (id == 23)
                            for (int i = -1; i <= 1; i++)
                            {
                                Box(u + i * 6, y + 3, 4, 10, 0xe9b540);
                                Oval(u + i * 6 + 1, y + 14, 1, 2, j == 0 ? 0x64dfff : 0xfc5635);
                            }
                        if (id >= 26)
                        {
                            Oval(u, y + 7, 8, 4, 0xffecbb);
                            Oval(u, y + 10, 8, 2, id == 26 ? 0x993234 : 0xff9e2f);
                        }
                    }
                }
            if (s < 0 || id < 26)
            {
                Box(cx - 55, 0, 110, 25, accent);
                Box(cx - 57, 24, 114, 4, Steel);
                Box(cx - 53, 20, 106, 2, LampColor);
            }
            if (id >= 26)
                Lantern(cx, 146);
        }
    }

    private void Dessert()
    {
        Oval(13, 6, 11, 6, 0xcde6eb);
        Oval(13, 9, 12, 4, 0xfff6df);
        Oval(13, 9, 10, 3, 0x9e3925);
        Oval(9, 10, 2, 1, 0xffda62);
        Line(15, 8, 29, 16, 0x426882, 2);
        Line(15, 9, 29, 17, 0xf0faff);
        Oval(16, 9, 4, 2, 0xa7c4d0);
    }
}
