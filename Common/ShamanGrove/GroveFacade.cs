using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.ShamanGrove.Grove.House;

namespace FracturedRefrain.Common.ShamanGrove;

// All three plates have the same origin at the centre of the threshold.
// Only the leaves move. The wall behind them is already lit.
internal sealed partial class GroveFacade : GroveCanvas
{
    internal const int Scale = 8, Half = 45, Top = 40;
    internal const int Width = Half * 2 * Scale, Height = (Top + 2) * Scale;

    private const int Dark = 0x271726, Iron = 0x432031, Wood = 0x834333,
        Edge = 0xd78549, Gold = 0xffc768, Cream = 0xffeca3;
    private readonly Grove.House house;
    private readonly int id, sign, dye;
    private readonly double r;
    private static readonly int[] Sides = [-1, 1];

    internal GroveFacade(int id, GroveScene.Plate layer = GroveScene.Plate.Outside)
        : base(Width, Height, Scale, Width / 2, Top * Scale, id * 734)
    {
        this.id = id;
        house = Grove.Building(id);
        r = house.Span * .5;
        sign = Math.Sign(house.Side);
        dye = id switch { 14 => 0x548659, 15 => 0xbc3e31, 16 => 0xc56332, 17 => 0x197887, _ => 0x264574 };
        if (layer == GroveScene.Plate.Leaves)
        {
            Leaves();
            return;
        }
        if (layer == GroveScene.Plate.Rim)
        {
            Rim();
            return;
        }
        ReturnWall();
        Beam(-r, house.Eave - .7, r, house.Eave - .7, .7);
        foreach (int s in Sides)
        {
            Beam(s * (r - 6), house.Eave, s * (r - .4), house.Eave - 5, .51);
            Post(s * r, house.Eave + .6, .96);
            Window(s * (r - 7.5), 4, id == 16 ? 10 : 7, id == 15 ? 7 : 5.5);
        }
        Portal();
        Roof();
        Dress();
        if (house.Floor == HarborMap.Ground)
            Array.Clear(Pixels, Top * Scale * Width, (Height - Top * Scale) * Width);
    }

    // Pixel rectangles, relative to the street camera. Integer tile boundaries
    // stay on texel boundaries when a margin clips the facade.
    internal static Rectangle Bounds(int id, Point camera)
    {
        Point door = Grove.Door(id);
        return new(door.X * 16 + 8 - camera.X - Half * 16, (door.Y - Top) * 16 - camera.Y,
            Width * 2, Height * 2);
    }

    internal static Rectangle Leaf(int s, float reveal)
    {
        int width = (int)Math.Round(40 * (1 - MathHelper.SmoothStep(0, 1, Math.Min(1, reveal * 4))));
        return new(s < 0 ? -40 : 40 - width, -96, width, 96);
    }

    internal static Color SurroundTint(float reveal) => Color.Lerp(Color.White, new Color(133, 144, 173), reveal);

    private void Beam(double x, double y, double a, double b, double size)
    {
        Stroke(x, y, a, b, size + .2, Dark);
        Stroke(x, y, a, b, size, Wood);
        Stroke(x, y + size * .6, a, b + size * .6, size * .22, Edge);
        Stroke(x, y - size * .52, a, b - size * .52, size * .19, Iron);
        Oval(x, y, size * .5, size * .5, Dark);
        Oval(x, y + .08, size * .24, size * .22, Gold);
    }

    private void Post(double x, double height, double w)
    {
        Box(x - w, height, 2 * w, height, Dark);
        Box(x - .77 * w, height, w * 1.35, height, Wood);
        Box(x - .67 * w, height, w * .36, height, Edge);
        for (double y = .5; y < height; y += 1.5)
            Box(x + J(.44 * w), y, .15, .5 + J(.43), 0x5c282b);
        foreach (double h in new[] { 1.2, height - 1.4 })
        {
            Box(x - w - .18, h + .7, w * 2 + .36, 1.5, Dark);
            for (int i = 0; i < 3; i++)
                Stroke(x - w, h - .5 + i * .38, x + w, h - .31 + i * .38, .14, i == 2 ? Gold : 0xa35839);
        }
    }

    private void Window(double x, double bottom, double width, double height)
    {
        double a = x - width / 2, top = bottom + height;
        Box(a - .8, top + .85, width + 1.6, height + 1.65, Dark);
        Box(a - .44, top + .46, width + .88, height + .92, Edge);
        Box(a - .25, top + .25, width + .5, height + .5, Iron);
        Halo(x, bottom + height / 2, width * 1.07, 0xff7122, .63);
        Box(a, top, width, height, 0xff8b24);
        Box(a + .22, top - .8, width - .44, height - 1, Gold);
        Box(a + .22, top - height * .47, width - .44, height * .47, Cream);
        for (double i = .4; i < width; i += .78)
            Box(a + i, bottom + 1 + J(.9), .5, 1, 0xe8933d);
        int count = id == 16 ? 5 : 3;
        for (int i = 1; i < count; i++)
            Box(a + i * width / count - .16, top, .36, height, Iron);
        Box(a, top - height * .35, width, .38, Iron);
        Beam(a - .7, bottom - .34, a + width + .7, bottom - .34, .42);
        Beam(a - 1, top + .65, a + width + 1, top + .65, .42);
    }

    private void Portal()
    {
        foreach (int s in Sides)
        {
            Post(s * 3, 7.9, .68);
            Beam(s * 3.1, 6.3, s * 4.6, 7.9, .34);
        }
        Beam(-4.8, 8.1, 4.8, 8.1, .65);
        Box(-2.5, 7.5, 5, 7.5, Dark);
        Box(-2.5, 7.15, 5, .83, Gold);
        for (int i = -2; i <= 2; i++)
            Box(i - .1, 7.2, .2, 1, Dark);
        Box(-2.5, 6, 5, 6, Gold);
        Box(-2.25, 5.7, 4.5, 5.7, Cream);
        Halo(0, 3.3, 4, 0xffbb4c, .24);
    }

    private void Leaves()
    {
        for (int i = 0; i < 10; i++)
        {
            double x = i * .5 - 2.5;
            Box(x, 6, .5, 6, Dark);
            Box(x, 5.88, .38, 5.88, i % 2 == 0 ? Wood : 0x66302d);
            Box(x, 5.88, .12, 5.88, Edge);
        }
        foreach (int s in Sides)
        {
            for (int j = 0; j < 3; j++)
                Box(s < 0 ? -2.5 : 0, .7 + j * 2.45, 2.5, .37, Iron);
            Oval(s * .58, 2.62, .39, .47, Dark);
            Oval(s * .58, 2.69, .21, .32, Gold);
        }
    }

    // All horizontal lines on the return converge at the same eye level.
    private double SideX(double t) => sign * r + t * house.Side;

    private void ReturnWall()
    {
        for (int i = 0; i < Math.Abs(house.Side) * Scale; i++)
        {
            double t = i / (double)(Math.Abs(house.Side) * Scale), x = SideX(t);
            double h = Recede(house.Eave + 1, t);
            Box(x, h, .16, h - Recede(0, t), Dark);
        }
        for (double y = .7; y < house.Eave; y += 1.17)
        {
            Stroke(SideX(0), y, SideX(1), Recede(y, 1), .54, 0x50252a, .36);
            Stroke(SideX(0), y + .32, SideX(1), Recede(y + .32, 1), .12, 0x803b32);
            for (int k = 0; k < 5; k++)
            {
                double t = .5 + J(.4);
                Stroke(SideX(t), Recede(y, t), SideX(t + .1), Recede(y, t + .1), .1, Iron);
            }
        }
        Post(SideX(1), Recede(house.Eave, 1), .67);
        for (int i = 0; i <= 54; i++)
        {
            double t = .2 + i / 90.0, x = SideX(t);
            double y = Recede(9.6, t);
            Box(x, y + .51, .2, y - Recede(4, t) + .81, Dark);
            Box(x, y, .2, y - Recede(4, t), i % 18 < 3 ? Iron : 0xff8f28);
            if (i % 18 >= 3)
                Box(x, Recede(7, t), .2, Recede(7, t) - Recede(4, t), Gold);
        }
        foreach (double h in new[] { 3.8, 7.1, 10.1 })
        {
            Stroke(SideX(.14), Recede(h, .14), SideX(.86), Recede(h, .86), .36, Dark);
            Stroke(SideX(.14), Recede(h + .2, .14), SideX(.86), Recede(h + .2, .86), .12,
                h == 7.1 ? Wood : Edge);
        }
        for (double t = .2; t <= .81; t += .6)
            Stroke(SideX(t), Recede(10, t), SideX(t), Recede(4, t), .24, Dark);
        Halo(SideX(.5), 6, 6, 0xff7424, .18);
    }
}
