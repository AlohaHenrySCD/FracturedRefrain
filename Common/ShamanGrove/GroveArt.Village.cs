using System;

namespace FracturedRefrain.Common.ShamanGrove;

internal sealed partial class GroveArt
{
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
        // Only the curved suspension ropes and rail remain on the street plate.
        for (int x = -28; x <= 28; x += 4)
        {
            double h = 7 - Drop((x + 28) / 56.0, 3);
            Box(x, deck + h, .67, h, 0x502329);
            Box(x, deck + h, .2, h, 0xf7b763);
        }
        Rope(-28, 28, deck + 7, 3);
        Rope(-28, 28, deck - 1, .6);
    }
}
