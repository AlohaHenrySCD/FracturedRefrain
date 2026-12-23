using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    // East harbour. X=3522..3719. Timber deck 3584..3696 at Y1044, sea at Y1050.
    internal static HarborFacade Jetty()
    {
        HarborFacade art = new(1584, 720);
        art.Dock();
        return art;
    }

    private void Dock()
    {
        const int y = 576, sea = y + 48, pier = 496, end = 1400;
        Color navy = new(32, 41, 71), metal = new(56, 86, 112), rope = new(113, 66, 53);
        Color oak = new(171, 88, 51), honey = new(239, 166, 85), cream = new(255, 232, 194);
        Color teal = new(39, 126, 142), tide = new(90, 224, 247), scarlet = new(207, 64, 57);

        void Beam(int x, int top, int x2, int bottom, int w = 6)
        {
            Line(x, top, x2, bottom, navy, w + 3);
            Line(x + 1, top + 1, x2 + 1, bottom + 1, rope, w + 1);
            Line(x + 1, top + 1, x2 + 1, bottom + 1, oak, w / 2 + 1);
            Line(x + 1, top + 1, x2 + 1, bottom + 1, honey, 1);
        }

        void Reel(int x, int v, int r)
        {
            Disc(x, v, r + 2, navy);
            Disc(x, v, r, honey);
            Disc(x, v, r - 3, rope);
            Disc(x, v, r / 2, metal);
            Disc(x, v, 2, Lime);
        }

        void LampPost(int x, int h)
        {
            int top = y - h;
            Beam(x - 3, top, x - 3, y - 10, 6);
            Rect(x - 10, y - 18, 22, 18, navy);
            Rect(x - 6, y - 18, 12, 18, metal);
            Rect(x - 7, y - 16, 14, 3, honey);
            Rect(x - 10, top + 12, 21, 4, navy);
            Rect(x - 9, top - 12, 18, 24, navy);
            Rect(x - 6, top - 10, 12, 20, Gold);
            Rect(x - 3, top - 9, 6, 18, Lip);
            Line(x - 12, top - 12, x, top - 22, navy, 4);
            Line(x, top - 22, x + 11, top - 12, navy, 4);
            Rect(x - 12, top - 13, 26, 5, navy);
            Rect(x - 12, top - 13, 26, 1, Sun);
            Spill(x, top, 42, .67f);
        }

        void Box(int x, int v, int w)
        {
            Rect(x, v - w, w, w, Deep);
            Rect(x + 2, v - w + 2, w - 4, w - 4, Brass);
            for (int i = 3; i < w - 6; i += 6)
                Rect(x + i, v - w + 2, 5, w - 4, oak);
            Beam(x + 2, v - w + 1, x + w - 6, v - 7, 3);
            Rect(x, v - w, w, 3, honey);
            Rect(x, v - 4, w, 2, Gold);
            Rect(x + 1, v - w, 2, w - 4, Gold);
            Rect(x + w - 4, v - w, 2, w - 4, Brass);
        }

        void RopeLine(int x, int y1, int x2, int y2, int drop, bool flag)
        {
            for (int i = x; i <= x2; i++)
            {
                float u = (i - x) / (float)(x2 - x);
                int v = (int)(y1 + (y2 - y1) * u + drop * 4 * u * (1 - u));
                Rect(i, v, 1, 2, navy);
                if (!flag)
                    continue;
                int n = (i - x) % 31;
                if (n < 16)
                {
                    Color color = ((i - x) / 31 % 3) switch { 1 => cream, 2 => scarlet, _ => Blue };
                    Rect(i, v + 2, 1, (8 - Math.Abs(8 - n)) * 2, color);
                }
            }
        }

        // A long open apron under the passenger hall.
        const int hallLeft = 89, hallRight = 453;
        for (int x = hallLeft; x < hallRight; x++)
            Plaster(x, y - 184, y, Chalk, new(183, 153, 157));
        for (int i = 0; i < 3; i++)
        {
            int x = hallLeft + 70 + 112 * i;
            Arch(x, y, 48, 145, Mauve);
            Arch(x, y, 45, 143, Lip);
            Arch(x, y, 41, 139, navy);
            Arch(x + 3, y, 36, 134, metal);
            Arch(x + 4, y, 34, 123, new(56, 57, 81));
            Rect(x - 29, y - 94, 65, 79, Brass);
            for (int v = 0; v < 62; v++)
                for (int u = 0; u < 55; u++)
                    Rect(x - 22 + u, y - 91 + v, 1, 1,
                        Pane((u - 27) / 27f, v / 62f, true, i == 0 ? -.24f : .39f, i + 2));
            for (int k = -1; k < 2; k++)
                Rect(x + k * 15, y - 93, 3, 67, navy);
            Rect(x - 28, y - 66, 60, 3, navy);
            Rect(x - 36, y - 30, 74, 30, rope);
            Rect(x - 36, y - 30, 74, 4, honey);
            for (int j = -1; j < 2; j++)
                Rect(x + j * 19 - 6, y - 23, 15, 20, oak);
            if (i == 1)
            {
                Rect(x - 18, y - 87, 38, 87, navy);
                Rect(x - 15, y - 83, 31, 82, teal);
                Rect(x, y - 83, 2, 81, navy);
                Rect(x + 4, y - 46, 3, 6, Sun);
            }
            LanternGlass(x, y - 111);
        }
        for (int x = hallLeft - 17; x < hallRight + 17; x++)
        {
            int h = Math.Min(63, Math.Min(x - hallLeft + 17, hallRight + 17 - x));
            for (int k = 0; k < h; k++)
            {
                Color shingle = k % 8 == 0 ? navy : k % 8 == 1 ? Sky : (x - k / 3) % 13 == 1 ? metal : Blue;
                Rect(x, y - 186 - k, 1, 1, shingle);
            }
        }
        Rect(hallLeft - 18, y - 187, hallRight - hallLeft + 36, 9, navy);
        Rect(hallLeft - 18, y - 187, hallRight - hallLeft + 36, 3, honey);
        Rect(hallLeft + 44, y - 251, hallRight - hallLeft - 86, 5, navy);
        Rect(hallLeft + 44, y - 251, hallRight - hallLeft - 86, 2, Sky);

        void Anchor(int x, int v)
        {
            Disc(x, v, 32, navy);
            Disc(x, v, 30, honey);
            Disc(x, v, 28, Blue);
            Disc(x, v - 15, 6, Chalk);
            Disc(x, v - 15, 3, Blue);
            Rect(x - 2, v - 11, 5, 32, Chalk);
            Rect(x - 12, v - 7, 25, 4, Chalk);
            for (int u = -18; u <= 18; u++)
                Rect(x + u, v + 15 - u * u / 25, 1, 4, Chalk);
            for (int k = -1; k <= 1; k += 2)
                Line(x + 18 * k, v + 3, x + 12 * k, v + 7, Chalk, 3);
        }

        Anchor(271, y - 184);
        foreach (int x in new[] { 85, 450 })
        {
            Pot(x, y, true);
            Vines(x, y - 169, 50);
        }

        // Cargo derrick, rigging, hooks.
        const int crane = 612;
        Beam(crane, y - 376, crane, y - 19, 18);
        Beam(crane - 22, y - 7, crane + 8, y - 101, 9);
        Beam(crane + 44, y - 8, crane + 10, y - 105, 9);
        Beam(crane + 10, y - 170, crane + 210, y - 284, 13);
        Beam(crane + 7, y - 231, crane + 110, y - 223, 9);
        Line(crane + 10, y - 369, crane + 215, y - 284, navy, 3);
        Line(crane + 12, y - 356, crane + 210, y - 277, navy, 2);
        Line(crane + 10, y - 370, crane - 75, y - 99, navy, 3);
        Reel(crane + 8, y - 357, 12);
        Reel(crane + 215, y - 281, 11);
        Rect(crane + 211, y - 278, 3, 143, navy);
        Rect(crane + 220, y - 278, 2, 143, navy);
        Reel(crane + 216, y - 135, 10);
        Rect(crane + 215, y - 130, 3, 18, navy);
        Line(crane + 215, y - 112, crane + 204, y - 102, navy, 4);
        Line(crane + 204, y - 102, crane + 216, y - 98, navy, 4);
        Line(crane + 216, y - 98, crane + 221, y - 107, navy, 4);
        for (int i = 0; i < 52; i++)
            Rect(crane + 12 + i, y - 376 + (int)(Math.Sin(i / 7f) * 4), 1, 24 - i / 3, i < 6 ? cream : scarlet);
        RopeLine(361, y - 247, crane + 6, y - 326, 63, true);
        Reel(crane + 22, y - 53, 26);
        for (int j = 0; j < 4; j++)
            Box(459 + 36 * j, y, 36);
        Box(478, y - 36, 33);
        Box(517, y - 36, 37);
        Box(516, y - 73, 33);

        // Platform tiles cover the top edge. Leave the beam and pilings exposed below.
        for (int x = pier; x < end - 10; x += 73)
        {
            if (x + 75 < end)
            {
                Beam(x, y + 9, x + 68, sea + 9, 6);
                Beam(x, sea + 8, x + 68, y + 9, 6);
            }
            Beam(x, y - 16, x, Height - 1, 13);
            Rect(x - 2, y - 17, 20, 6, honey);
            Rect(x - 1, y + 22, 16, 5, metal);
        }
        // Star tide is behind the wall pass. Fade the pilings into it with
        // premultiplied alpha so the moving light shafts show through.
        for (int row = sea; row < Height; row++)
        {
            float depth = (row - sea) / (float)(Height - sea);
            for (int x = pier; x < end; x++)
            {
                int k = row * Width + x;
                if (Pixels[k].A != 0)
                    Pixels[k] = Color.Lerp(Pixels[k], new Color(28, 68, 115), .38f + depth * .55f)
                        * (.8f * (1 - depth) * (1 - depth));
            }
        }
        Rect(pier, y, end - pier, 16, navy);
        Rect(pier, y, end - pier, 5, honey);
        Rect(pier, y + 6, end - pier, 6, oak);
        for (int x = pier; x < end - 24; x += 24)
        {
            Rect(x, y, 1, 6, rope);
            Rect(x + 3, y + 1, 2, 2, navy);
            Rect(x + 8, y + 6, 1, 6, rope);
        }
        for (int x = 690; x < end - 24; x += 88)
        {
            Beam(x, y - 25, x, y - 6, 8);
            Rect(x - 2, y - 26, 15, 4, cream);
            if (x + 88 < end - 20)
                RopeLine(x + 3, y - 21, x + 91, y - 21, 11, false);
        }
        LampPost(39, 92);
        LampPost(690, 104);
        LampPost(1041, 105);
        Box(731, y, 29);
        Box(760, y, 28);
        Box(943, y, 39);
        Box(982, y, 36);
        Box(955, y - 39, 34);

        // A blue daymark above the gangway.
        const int mast = 1320;
        Beam(mast - 3, y - 223, mast - 3, y - 8, 9);
        Beam(mast - 27, y - 144, mast + 32, y - 144, 5);
        Anchor(mast, y - 111);
        RopeLine(1041, y - 105, mast, y - 163, 38, true);
        for (int x = 0; x < 96; x++)
        {
            int top = y - 218 + (int)(Math.Sin(x / 12.0) * 6);
            Rect(mast + 5 + x, top, 1, 42 - x * 2 / 5, new(22, 52, 115));
            Rect(mast + 5 + x, top + 2, 1, 3, tide);
            if (x < 36)
                Rect(mast + 5 + x, top + 17, 1, 5, Chalk);
        }
        Rect(mast - 10, y - 230, 24, 19, navy);
        Rect(mast - 6, y - 228, 16, 14, tide);
        Rect(mast - 3, y - 228, 10, 14, Lip);
        Rect(mast - 12, y - 231, 28, 3, honey);
    }
}
