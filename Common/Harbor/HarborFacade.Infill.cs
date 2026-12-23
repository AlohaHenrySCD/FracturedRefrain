using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    // Width and height are measured in tiles, with 56 texels of headroom for roof props.
    private static HarborFacade BlockHouse(int width, int height, int n)
    {
        int w = width * 8, h = height * 8;
        HarborFacade art = new(w, h + 56);
        int y = art.Height;
        int step = n == 2 ? 40 : 70;
        Color wall = n % 2 == 0 ? Lime : Chalk;
        for (int x = 0; x < w; x++)
        {
            int top = 56 + (x > w * 2 / 3 ? step : 0);
            bool side = x > w - 32;
            art.Plaster(x, top, y, side ? Mauve : wall, side ? Dusk : new Color(197, 159, 161));
        }
        if (n == 3)
        {
            art.Bay(122, y - 130, 3, 22, 69, true, true);
            art.Slot(286, y - 56, 19, 65, false, true);
            art.Round(104, y - 63, 26);
            art.Pergola(91, 56);
            art.Pot(277, 56 + step, true);
        }
        else if (n == 1)
        {
            art.Slot(72, y - 135, 15, 64, false, true, false);
            art.Bay(135, y - 39, 2, 20, 61, true, true);
            art.Laundry(98, 56);
        }
        else
        {
            if (h > 208)
                art.Slot(w / 3, y - h + 135, 17, 57, true, false);
            if (w < 105)
                art.Slot(w / 3, y - 22, 10, 42, false, false);
            else
                art.Slot(w / 3, y - 26, 14, 54, false, true, false);
            if (w > 220)
                art.Bay(w * 2 / 3, y - 30, 2, 17, 55, true, false);
            art.Pot(w / 3, 56, false);
        }
        return art;
    }

    private static HarborFacade YardMarket(int kind)
    {
        HarborFacade art = new(168, 133);
        Color stripe = kind == 1 ? Blue : new Color(180, 68, 59);
        for (int i = 0; i < 2; i++)
        {
            int x = 17 + i * 129;
            art.Rect(x, 24, 7, 110, Deep);
            art.Rect(x, 25, 4, 110, Brass);
            art.Rect(x, 25, 1, 110, Gold);
        }
        art.Rect(10, 90, 148, 43, Deep);
        art.Rect(12, 90, 144, 40, Brass);
        for (int j = 16; j < 152; j += 9)
            art.Rect(j, 93, 7, 34, Clay);
        art.Rect(9, 90, 150, 4, Sun);
        art.Rect(9, 113, 150, 6, Brass);
        for (int j = 0; j < 7; j++)
            art.Disc(38 + j * 15, 82, 8, j % 3 == 0 ? Gold : Pine);
        for (int j = 0; j < 6; j++)
            art.Disc(45 + j * 15, 77, 6, j % 3 == 0 ? Leaf : Clay);
        for (int j = 0; j < 12; j++)
        {
            int x = j * 14;
            Color c = j % 2 == 0 ? stripe : Lip;
            art.Rect(x, 10, 14, 25, c);
            art.Disc(x + 7, 34, 7, c);
            art.Rect(x + 1, 10, 13, 3, Sun);
        }
        art.LanternGlass(23, 59);
        art.LanternGlass(142, 59);
        return art;
    }
}
