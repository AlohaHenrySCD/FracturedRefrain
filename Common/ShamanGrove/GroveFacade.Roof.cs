using System;
using static FracturedRefrain.Common.ShamanGrove.Grove.House;

namespace FracturedRefrain.Common.ShamanGrove;

internal sealed partial class GroveFacade
{
    private void Roof()
    {
        // Project the ridge, purlins and courses of shingles towards the
        // same vanishing point as the log wall. The front stays in elevation.
        double Far(double x) => x + house.Side + (sign * r - x) * .31;
        double peak = house.Peak + sign * house.Hip;
        double edge = sign * (r + 2.1);
        double rise = house.Roof(edge) + 1;
        int moss = id switch { 14 => 0x779040, 15 => 0xbd7d2b, 16 => 0x985133, 17 => 0x898547, _ => 0x466961 };
        int light = id switch { 14 => 0xbec64e, 15 => 0xf4b73f, 16 => 0xd88342, 17 => 0xdabf55, _ => 0x92a663 };
        int shade = id switch { 14 => 0x40572f, 15 => 0x764126, 16 => 0x572930, 17 => 0x51482e, _ => 0x243748 };
        // Work from the far verge forward, laying one shingle over the next.
        // Both ends of every shingle follow the projected slope.
        for (int i = 0; i < 9; i++)
        {
            double x = edge + (peak - edge) * i / 9;
            double a = edge + (peak - edge) * (i + 1) / 9;
            double y = house.Roof(x) + 1.46, b = house.Roof(a) + 1.46;
            int n = (int)Math.Abs(Far(x) - x) * 2;
            for (int j = n; j >= 0; j--)
            {
                double t = (double)j / n;
                double u = x + (Far(x) - x) * t, v = Recede(y, t) + J(.23);
                double p = a + (Far(a) - a) * t, q = Recede(b, t);
                int c = rng.Next(5) < 2 ? shade : moss;
                Stroke(u, v, p, q, .76, shade);
                Stroke(u, v + .33, p, q + .37, .56, c);
                if (rng.Next(4) == 0)
                    Stroke(u, v + .2, p, q + .47, .12, light);
            }
        }
        // Break the broad side planes into overlapping, shadowed courses.
        for (int row = 1; row < 7; row++)
        {
            double x = edge + (peak - edge) * row / 7, h = house.Roof(x) + 1.4;
            double a = Far(x), b = Recede(h, 1);
            Stroke(x, h, a, b, .18, Dark, .1);
            Stroke(x, h + .28, a, b + .24, .18, moss, .13);
            for (int j = 0; j < 18; j++)
            {
                double t = rng.NextDouble(), u = x + (a - x) * t;
                double v = h + t * (b - h) + J(.18);
                Stroke(u, v + .34, u + sign * .47, v + .07, .14, j % 3 == 0 ? light : moss);
            }
        }
        Beam(edge, rise - .2, Far(edge), Recede(rise - .2, 1), .58);
        Beam(peak, house.Ridge + 1.5, Far(peak), Recede(house.Ridge + 1.5, 1), .74);
        for (int j = 0; j <= 60; j++)
        {
            double t = j / 60.0;
            double x = peak + t * (Far(peak) - peak), h = Recede(house.Ridge + 2.7, t);
            Stroke(x, h + .55, x + sign * .74, h - .73 + J(.31), .5, j % 4 == 1 ? light : moss, .19);
        }
        // Front bargeboards shelter the end grain of the exposed rafters.
        for (int s = -1; s <= 1; s += 2)
        {
            double a = house.Peak + s * house.Hip, b = s * (r + 2.2);
            Beam(a, house.Ridge, b, house.Roof(b), .81);
            for (double u = .6; u < Math.Abs(b - a); u += 2.35)
            {
                double x = a + s * u, y = house.Roof(x);
                Oval(x, y - .28, .58, .67, Dark);
                Oval(x, y - .24, .4, .44, Edge);
                Oval(x, y - .25, .21, .28, Wood);
            }
        }
        for (double x = -r - 2; x < r + 2; x += .15)
        {
            double h = house.Roof(x);
            Box(x, h + 3, .2, 2.8 + J(.47), shade);
        }
        for (int tier = 0; tier < 3; tier++)
        for (double x = -r - 2; x < r + 2; x += .25)
        {
            double h = house.Roof(x) + .82 + tier * 1.05 + J(.38);
            double lean = Math.Sign(x - house.Peak) * (.75 + J(.4));
            int c = tier == 0 ? shade : tier == 1 || rng.Next(3) == 0 ? moss : light;
            Stroke(x, h + .78, x + lean, h - .68 + J(.49), .54, c, .13);
            if (rng.Next(4) == 0)
                Oval(x, h, .23, .14, tier == 2 ? Gold : light);
        }
        if (id == 16)
            return;
        for (int i = 0; i < 33; i++)
        {
            double x = J(r + 1), y = house.Roof(x) + 3;
            Stroke(x, y, x + J(.94), y + .9 + J(.7), .16, moss, .06);
            if (i % 3 == 0)
                Oval(x, y + .5, .28, .22, Gold);
        }
    }

    private void Canopy(double x, double y, double span, double height, int color)
    {
        for (double dx = -span; dx < span; dx += .125)
        {
            double t = Math.Abs(dx / span), h = height * (1 - t) * (1 - t) + t * t * t;
            Box(x + dx, y + h, .14, 2.5 + J(.25), Dark);
            Box(x + dx, y + h, .14, 1.8 + J(.24), color);
            Box(x + dx, y + h + .1, .14, .3 + J(.13), Edge);
            if (rng.Next(9) == 0)
                Box(x + dx, y + h - .45, .16, 1 + J(.5), Gold);
        }
        foreach (int s in Sides)
        {
            double u = x + span * s;
            Stroke(u - s, y, u + s, y + 2, .46, Dark, .18);
            Stroke(u - s, y + .24, u + s, y + 2.2, .24, Gold, .09);
        }
    }

    private void Mask(double x, double y, bool skull)
    {
        int bone = skull ? 0xf3d79b : 0xcb6334;
        foreach (int s in Sides)
        {
            Stroke(x + s, y + 1, x + s * 4, y + 3.7, .94, Dark, .52);
            Stroke(x + s * 4, y + 3.7, x + s * 5, y + 6, .55, Dark, .09);
            Stroke(x + s, y + 1.4, x + s * 4, y + 3.9, .62, bone, .31);
            Stroke(x + s * 4, y + 3.7, x + s * 5, y + 6, .3, Cream, .06);
            for (int i = 0; i < 5; i++)
            {
                double end = x + s * (7.3 - i * .8);
                Stroke(x + s, y + 1.5 - i * .6, end, y + 2 - i, .6, Dark, .37);
                Stroke(x + s, y + 1.6 - i * .6, end, y + 2.1 - i, .42, i % 2 == 0 ? Gold : dye, .14);
            }
        }
        Stroke(x, y + .8, x, y - 3.6, 3.2, Dark, 1.15);
        Stroke(x, y + 1, x, y - 3.3, 2.7, bone, .85);
        foreach (int s in Sides)
        {
            Stroke(x + s * 2, y + 1, x + s * .5, y - .5, .65, Dark, .45);
            Oval(x + s * 1.43, y + .34, .29, .34, skull ? 0x6ffff9 : Gold);
            Stroke(x + s * 2, y + 1.9, x + s * .25, y + .5, .26, Cream);
        }
        Oval(x, y - 2, .48, .87, Dark);
        Oval(x, y + 1.69, .43, .76, dye);
    }

    private void Cloth(double x, double top, double width, double height, int c, double tilt = 0)
    {
        for (double u = -width / 2; u <= width / 2; u += .125)
        {
            double y = top + tilt * u, h = height - Math.Abs(u) * .68;
            Box(x + u, y, .15, h, (int)((u + width) * 3) % 5 == 0 ? Dark : c);
            Box(x + u, y - h + .85, .15, .31, Gold);
            Box(x + u, y - h + 1.3, .15, .12, Edge);
        }
        double m = top - height * .39;
        foreach (int s in Sides)
        {
            Stroke(x, m + width * .42, x + s * width * .32, m, .16, Gold);
            Stroke(x, m - width * .42, x + s * width * .32, m, .16, Gold);
        }
        Oval(x, m, width * .1, width * .14, Cream);
    }

    private void Herbs(double x, double top)
    {
        for (int i = -2; i <= 2; i++)
        {
            double u = x + i * 1.85, h = top - 2.4 + J(.52);
            Stroke(u, top, u, h, .1, Gold);
            for (int k = 0; k < 11; k++)
            {
                double a = u + J(.83), b = h - 1.7 + J(1.37);
                Stroke(u, h + .3, a, b, .11, 0x546635, .34);
                Oval(a, b, .23, .44, k % 3 == 0 ? 0xb4c453 : i % 2 == 0 ? 0x799139 : 0xc65568);
            }
            Box(u - .45, h + .08, .9, .26, Gold);
        }
    }

    private void Jar(double x, double y, int c)
    {
        Oval(x, y + 1, 1.15, 1.22, Dark);
        Oval(x, y + 1, .98, 1.04, c);
        Box(x - .71, y + 2.29, 1.42, .49, Edge);
        Box(x - .97, y + 1.17, 1.94, .26, Gold);
        Oval(x - .52, y + 1.57, .18, .25, Cream);
    }

    private void Dress()
    {
        switch (id)
        {
            case 14:
                Herbs(-13, 12.4);
                Herbs(11, 13.3);
                Beam(19, 3, 31, 3.1, .38);
                for (int i = 0; i < 4; i++)
                    Jar(21.6 + i * 2.51, 3.45, i % 2 == 0 ? 0xb55438 : 0x498377);
                Cloth(-18.4, 12.6, 4.1, 10, dye);
                Oval(-1, 14, 3.7, 3.7, Dark);
                Oval(-1, 14, 3.22, 3.22, dye);
                for (int i = -1; i <= 1; i++)
                    Stroke(-1, 12, -1 + i * 2.1, 15.9 - i * i * 1.46, .22, Cream, .65);
                break;
            case 15:
                foreach (int s in Sides)
                {
                    Post(s * 7.6, 13, 1.15);
                    Cloth(s * 21.9, 14.7, 4.2, 12.7, dye);
                    Lantern(s * 9.5, 12, 3.2);
                }
                foreach (int s in Sides)
                {
                    Stroke(0, 27, s * 6, 32, .76, Dark, .19);
                    Stroke(0, 27.4, s * 6, 32.3, .45, Edge, .08);
                    Stroke(s * 4, 30.8, s * 4, 29, .12, Gold);
                    Oval(s * 4, 28.9, .37, .55, Cream);
                }
                Window(0, 17, 17, 5.2, false);
                Canopy(0, 12.7, 11, 3.7, 0x9b5427);
                Canopy(0, 22.7, 12, 5.7, 0xa2772d);
                Mask(0, 14.2, false);
                break;
            case 16:
                for (int i = 0; i < 3; i++)
                for (int k = 0; k < 5 - i; k++)
                {
                    double x = -33 + 2.52 * k + i * 1.26, y = 1.3 + i * 2.14;
                    Stroke(x, y, x + 2.3, y + .24, 1.27, Dark);
                    Oval(x, y, 1.04, 1.04, Edge);
                    Oval(x, y, .74, .74, Wood);
                    Oval(x, y, .44, .44, 0xe69950);
                    Oval(x, y, .19, .19, Iron);
                }
                Beam(-18, 11.7, 15, 11.7, .58);
                for (int s = -1; s <= 1; s += 2)
                {
                    Beam(1.6 - s * 2.5, 12.2, 1.6 + s * 3, 16.8, .36);
                    Stroke(1.6 + s * 2.1, 16.5, 1.6 + s * 4.2, 15, .45, 0xbac1aa, .97);
                }
                break;
            case 17:
                Window(-4, 17.5, 8.8, 5.8, false);
                Canopy(-4, 24, 7, 4, 0x786534);
                Beam(-18, 16, 18, 12.8, .27);
                Beam(18, 12.8, 32, 10.1, .29);
                for (int i = 0; i < 11; i++)
                {
                    double x = i * 4.5 - 16;
                    int c = (i % 4) switch { 0 => 0x368487, 1 => 0xe09939, 2 => 0x9c3753, _ => 0x605189 };
                    Cloth(x, x > 18 ? 12.6 - (x - 18) * .19 : 14.3 - x * .089,
                        3.73, x > 17 ? 7 + J(2) : 4.4 + J(1.1), c, x > 17 ? -.19 : -.089);
                }
                break;
            case 18:
                Canopy(0, 13.8, 22.5, 6.9, 0x334f54);
                Canopy(0, 21.9, 12, 5.8, 0x314b56);
                foreach (int s in Sides)
                {
                    Cloth(s * 17.6, 13.3, 4.6, 12.2, dye);
                    Lantern(s * 9, 21.1, 3.1);
                    for (int k = 0; k < 4; k++)
                    {
                        double x = s * (3.4 + k * 1.2), y = 12 + J(1.3);
                        Stroke(x, 16, x, y, .12, Gold);
                        Stroke(x, y, x, y - 1.56, .38, Cream, .05);
                    }
                }
                Mask(0, 17.7, true);
                Cloth(-27, 10, 4.9, 9, dye, .21);
                break;
        }
    }
}
