using System;

namespace FracturedRefrain.Common.ShamanGrove;

internal sealed partial class GroveFacade
{
    // Placed after native walls and before the actual torches, furniture and actors.
    // The parts outside the walkable section are repeated by the final world mask.
    private void Section()
    {
        Boards(true);
        foreach (int s in Sides)
        {
            Post(s * 6.6, house.Roof(s * 6.6), .64);
            Post(s * 16.6, house.Roof(s * 16.6), .67);
            Window(s * 12, 5, 7, 6, true);
            Beam(s * (r - 6), house.Eave, s * r, house.Eave - 5.4, .58);
            Beam(s * 6.5, house.Eave, house.Peak + s * house.Hip, house.Ridge, .58);
            if (id == 14)
                Herbs(s * 11.5, house.Roof(s * 12) - .6);
            else
                Cloth(s * 8.2, house.Roof(s * 8.2) - .5, 2.65, 6, dye);
            Lantern(4 * s, house.Eave - .6, house.Eave - 10);
            Halo(s * 4, 6, 8, 0xff8622, .34);
            Halo(s * (r - 2.5), 7.5, 9, 0xff8c29, .46);
        }
        Portal(true);
        if (id is 15 or 18)
            Mask(0, house.Eave + 2, id == 18);
        if (id == 14)
        {
            foreach (int s in Sides)
            {
                Beam(s * 8, 2.9, s * 16, 2.9, .32);
                for (int i = 0; i < 3; i++)
                    Jar(s * (9.4 + 2.5 * i), 3.35, i % 2 == 0 ? 0x718d54 : 0xc35331);
            }
        }
        if (id == 17)
            for (int i = -2; i <= 2; i++)
                Cloth(i * 2.6, 18 - .3 * i, 2.45, 6 + J(1), i % 2 == 0 ? dye : 0xbd4255, -.11);

        Beam(-r - 1.4, -.96, r + 1.4, -.96, .92);
        Box(-r - 1, 0, r * 2 + 2, .2, Gold);
        for (double x = -r; x < r; x += 2)
            Oval(x, -.92, .24, .22, Iron);
        foreach (int s in Sides)
        {
            double x = s * (r + .52), a = house.Peak + s * house.Hip;
            Post(x, house.Eave + .73, 1.03);
            Beam(x, house.Eave + .5, a, house.Ridge + .88, 1.14);
            Beam(x, house.Eave + 1.8, a, house.Ridge + 2.14, .4);
            Oval(x, house.Eave, .84, .84, Dark);
            Oval(x, house.Eave, .57, .57, Edge);
            Oval(x, house.Eave, .28, .28, Iron);
        }
        Beam(house.Peak - house.Hip, house.Ridge + .86, house.Peak + house.Hip, house.Ridge + .86, 1.16);
    }
}
