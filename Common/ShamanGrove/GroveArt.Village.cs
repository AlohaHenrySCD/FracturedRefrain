using System;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.ShamanGrove;

internal sealed partial class GroveArt
{
    private void Bark(Grove.Branch limb)
    {
        var (x, y, radius, a, b, tip) = limb;
        Stroke(x, y, a, b, radius, 0x49242c, tip);
        for (int k = 0; k < 21; k++)
        {
            double offset = J(.92), wave = J(1.2);
            double u = x + radius * offset, v = y;
            int c = rng.Next(5) switch { 0 => 0x36202b, 1 => 0x75382d, 2 => 0x5f302c, 3 => 0x2e1a26, _ => 0x874333 };
            for (int i = 1; i <= 10; i++)
            {
                double t = i * .1, r = radius + t * (tip - radius);
                double d = (offset + .12 * Math.Sin(t * 7 + wave)) * r;
                double next = x + t * (a - x) + d, top = y + t * (b - y) + (a - x) * d / 38;
                Stroke(u, v, next, top, r * .064 * Math.Sin(t * Math.PI) + .06, c);
                u = next;
                v = top;
            }
        }
    }

    private void Crown(double x, double y, double radius)
    {
        Oval(x, y, radius * .91, radius * .4, 0x39172d);
        for (int tier = 0; tier < 4; tier++)
        {
            for (int i = 0; i < 31; i++)
            {
                double dx = J(radius), h = y + radius * (.19 * tier - .37) + J(5) - dx * dx / radius * .28;
                double r = 5 + J(2);
                int shade = tier switch { 0 => 0x50182f, 1 => 0x741e35, 2 => 0xa52e32, _ => 0xcb4829 };
                int light = tier switch { 0 => 0x77203c, 1 => 0xa73537, 2 => 0xd7512b, _ => 0xff852e };
                Oval(x + dx, h, r, r * .7, shade);
                for (int j = 0; j < 30; j++)
                {
                    double a = x + dx + J(r), b = h + J(r * .73);
                    Stroke(a, b, a + J(1.1), b - 1.1, .58, j % 3 == 0 ? light : shade, .13);
                }
            }
        }
    }

    private void Giant(int side)
    {
        foreach (var limb in Grove.Limbs(side))
            Bark(limb);
        foreach (int sign in new[] { -1, 1 })
        {
            double x = side * 75, y = sign == side ? 50 : 69;
            for (int i = 0; i < 8; i++)
            {
                double a = x + sign * (35 + J(6)), b = y + 24;
                Stroke(a, b, a, b - 13 + J(8), .21, 0x52432c);
            }
            Lamp(x + sign * 35, y + 8);
        }
        foreach (var (x, y, r) in Grove.Crowns)
            Crown(x * side, y + J(2), r);
        // Fox masks flank the two landings, facing the village clearing.
        double face = side * 81;
        Halo(face, 56, 10, 0xf6752a, .16);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Stroke(face + sign * 3, 59, face + sign * 6, 64, 2.2, 0x2e1923, .36);
            Stroke(face + sign * 3, 59, face + sign * 6, 64, 1.45, 0xd28040, .14);
        }
        Stroke(face, 58, face, 50, 5.3, 0x321c26, 1.6);
        Stroke(face, 58, face, 51, 4.6, 0xb66436, 1.2);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Stroke(face + sign * 4, 60, face + sign, 56, .81, 0xf9b76c, .39);
            Stroke(face + sign * 3.6, 58, face + sign, 55, .93, 0x321c27, .52);
            Oval(face + sign * 2.2, 56.5, .48, .61, 0xffdd7a);
            Stroke(face + sign, 55, face, 52, .46, 0xfad48b);
        }
        Oval(face, 52, .77, .53, 0x281827);
        Spiral(side * 80, 76, 4.3, 0xc57b47);
    }

    private void Spiral(double x, double y, double r, int color)
    {
        for (int i = 0; i <= 110; i++)
        {
            double a = i * .112, d = r * i / 110;
            Oval(x + Math.Cos(a) * d, y + Math.Sin(a) * d, .25, .25, color);
        }
    }

    private void Lamp(double x, double y)
    {
        Halo(x, y, 6.3, 0xff8424, .42);
        Box(x - 1.4, y + 1.9, 2.8, 3.8, 0x421d27);
        Box(x - 1, y + 1.45, 2, 2.9, 0xff8f20);
        Box(x - .66, y + 1, 1.32, 2, 0xffed84);
        Box(x - 1.5, y + 1.7, 3, .32, 0xffb83c);
        Box(x - .3, y + .75, .6, 1.6, 0xfffbd0);
    }

    private static double Drop(double t, double sag) => 4 * t * (1 - t) * sag;
    private void Rope(int left, int right, double h, double sag)
    {
        for (int i = 0; i <= (right - left) * Scale; i++)
        {
            double t = i / (double)((right - left) * Scale);
            double y = h - Drop(t, sag);
            Box(left + i / (double)Scale, y, .2, .6, 0x442330);
            Box(left + i / (double)Scale, y, .2, .25, 0xd18c54);
        }
    }

    private void Bridge()
    {
        const int deck = Grove.Rise;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= deck; i++)
            {
                int x = side * (Grove.Stair - i);
                Box(x, i - .65, 1.1, 1.8, 0x47232a);
                Box(x, i - .57, 1.1, .33, 0xba6e42);
                if (i % 5 == 0)
                    Box(x, i + 3, .7, 4, 0x5c3030);
            }
            Stroke(side * (Grove.Stair - 5), 8, side * (Grove.Stair - deck), deck + 3, .25, 0xc38148);
            for (int u = 26; u < 102; u += 14)
                Stroke(side * u, deck - 1, side * (u + Math.Sign(72 - u) * 12), deck - 13,
                    1.4, 0x522930, .7);
        }
        for (int x = -101; x < 102; x++)
        {
            Box(x, deck - .43, 1, 1.7 + J(.28), 0x47232a);
            Box(x, deck - .45, .85, .7, x % 2 == 0 ? 0xbc7042 : 0x965035);
            if (x % 4 == 0)
            {
                double h = Math.Abs(x) < 28 ? 7 - Drop((x + 28) / 56.0, 3) : 4;
                Box(x, deck + h, .67, h, 0x502329);
                Box(x, deck + h, .2, h, 0xf7b763);
            }
        }
        Rope(-28, 28, deck + 7, 3);
        Rope(-28, 28, deck - 1, 3);
        for (int side = -1; side <= 1; side += 2)
        {
            Box(side * 28 - .5, deck + 8, 1.4, 10, 0x673934);
            Lamp(side * 28, deck + 9);
            Banner(side * 91, deck - 2, side < 0 ? 0xbf5422 : 0x932934);
            for (int i = 0; i < 16; i++)
            {
                double u = side * (107 + J(6));
                Stroke(u, 0, u + J(3), 3 + J(2), .72, i % 2 == 0 ? 0x9d3c27 : 0xd17533, .07);
            }
        }
        Rope(-9, 46, deck - 2, 8);
        for (int i = 1; i <= 7; i++)
        {
            double x = -9 + 55 * i / 8.0, y = deck - 2 - Drop(i / 8.0, 8);
            Stroke(x, y, x, y - 3, .16, 0xa96939);
            Lamp(x, y - 4);
        }
    }

    private void Banner(double x, double top, int color)
    {
        for (int i = -18; i <= 18; i++)
            Box(x + i / 6.0, top, .18, 12 - Math.Abs(i) * .18, color);
        Spiral(x, top - 5, 2, 0xffbd62);
        Stroke(x - 4, top, x + 4, top, .3, 0xd99155);
    }

    private void Hearth()
    {
        foreach (int u in new[] { -118, -59, 31, 110 })
        {
            Box(u - 2, 3, 4.4, 3, 0x3a1d25);
            for (int i = 0; i < 5; i++)
                Box(u - 2 + i * .86, 2.9, .68, 2.8, i % 2 == 0 ? 0x81422e : 0x9a5c36);
            Box(u - 2.2, 3.6, 4.7, .8, 0xc5844f);
            Box(u - 2, 1, 4.3, .45, 0x432332);
            if (u > 0)
                Oval(u, 4, 1.25, .94, 0xad6137);
        }
        int x = Grove.Fire.X - Grove.Center;
        Halo(x, 3, 13, 0xff751b, .45);
        for (int i = -4; i <= 4; i++)
        {
            Oval(x + i * 1.2, 1, .95, .82, 0x473041);
            Oval(x + i * 1.2, 1.3, .81, .43, 0x936458);
            Stroke(x + i * .66, 1.6, x + i * .6 + J(1), 4.5 + J(2), .88, 0xff7221, .08);
            Stroke(x + i * .55, 1.5, x + i * .53, 3 + J(1), .6, 0xffed69, .08);
        }
        Oval(x, 6, 3.6, 2.3, 0x2e202c);
        Box(x - 4, 7.7, 8, .65, 0xb57349);
        Box(x - 3.7, 8, 7.4, .45, 0x412633);
        for (int i = 0; i < 22; i++)
            Oval(x + J(5), 11 + J(7), .14, .2, 0xffbd4e);
    }
}
