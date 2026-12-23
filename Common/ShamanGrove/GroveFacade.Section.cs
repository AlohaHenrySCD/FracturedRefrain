namespace FracturedRefrain.Common.ShamanGrove;

internal sealed partial class GroveFacade
{
    // Used only outside the final cutaway. The playable interior is native.
    private void Rim()
    {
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
