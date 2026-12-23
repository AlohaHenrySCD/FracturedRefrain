using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    // Recessed masonry. The red seam is only visible while the visitor holds the flame in place.
    internal static HarborFacade BeaconDoor(bool open)
    {
        HarborFacade art = new(49, 63);
        Color rim = open ? new(255, 100, 74) : Brass;
        art.Arch(24, 63, 23, 61, Shade);
        art.Arch(24, 63, 22, 60, Iron);
        art.Arch(24, 63, 19, 57, Deep);
        art.Arch(24, 63, 17, 55, rim);
        art.Arch(24, 63, 16, 54, Ink);
        for (int side = -1; side <= 1; side += 2)
        {
            int x = 24 + side * 21;
            for (int y = 25; y < 60; y += 7)
                art.Rect(x - 1, y, 3, 1, Shade);
            art.Rect(x - 3, 23, 7, 3, Gold);
            art.Rect(x - 3, 24, 7, 2, Brass);
            art.Rect(x - 3, 57, 7, 6, Shade);
        }
        if (!open)
        {
            art.Arch(24, 63, 15, 53, Deep);
            for (int i = 0; i < 6; i++)
                art.Rect(10, 26 + 6 * i, 29, 1, Shade);
            art.Rect(24, 10, 1, 53, Ink);
        }
        art.Disc(24, 20, 10, Ink);
        art.Disc(24, 20, 9, open ? Sun : Gold);
        art.Disc(24, 20, 8, Deep);
        art.Line(24, 14, 20, 22, rim, 2);
        art.Line(24, 14, 27, 22, rim, 2);
        art.Line(20, 22, 24, 25, rim);
        art.Line(28, 22, 24, 25, rim);
        art.Rect(4, 60, 41, 3, Iron);
        art.Rect(6, 60, 37, 1, open ? Sun : Shade);
        return art;
    }
}
