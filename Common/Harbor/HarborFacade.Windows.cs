using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    private static float Sat(float x) => Math.Clamp(x, 0f, 1f);

    // u runs left to right (-1..1), v from lintel to sill (0..1).
    private static Color Pane(float u, float v, bool warm, float offset, int seed)
    {
        float p = offset + u * .416f;
        float height = .69f + .043f * (seed % 4 - 2);
        float dy = v - height;
        float falloff = dy * dy * 5.75f + p * p * .94f;
        float lamp = 1f / (1 + falloff * 1.68f);
        float rim = Sat((1 - Math.Abs(u)) * 4.2f) * Sat((1 - v) * 12f) * Sat(v * 6);
        float reflection = Sat(1f - Math.Abs(v - .31f - u * .058f) * 3.5f);
        float fold = .018f * MathF.Sin(18 * u + v * 3 + seed) + .016f * MathF.Cos(22 * u - 3 * v);
        Color shadow = new(67, 64, 88);
        Color pane;
        if (warm)
        {
            float bounce = .24f + lamp * .77f + fold;
            pane = Color.Lerp(new Color(121, 80, 94), new Color(255, 201, 129), Sat(bounce));
            pane = Color.Lerp(pane, new Color(138, 129, 162), reflection * .28f);
        }
        else
        {
            pane = Color.Lerp(new Color(60, 78, 110), new Color(141, 144, 181), .16f + reflection * .58f + fold);
            float amber = Sat(1f - Math.Abs(v - .68f - u * .032f) * 12f);
            pane = Color.Lerp(pane, new Color(213, 154, 158), .19f * amber);
        }
        if (v < .55f)
        {
            // A single band of sky runs through adjacent lights. Keep the
            // lamp and its reflection on the sill below the cool glass.
            float tilt = .048f * u + .017f * MathF.Sin(2.7f * u + seed * .36f);
            float q = v - tilt - (seed % 5 - 2) * .012f;
            float wash = Sat((.51f - q) * 3.15f) * Sat((.55f - v) * 10f);
            float glow = Sat(1 - MathF.Abs(q - .245f) * 6.5f);
            float wisp = Sat(1 - MathF.Abs(q - .285f) * 26f) * Sat(.7f - u * .6f);
            Color sky = Color.Lerp(new Color(136, 112, 221), new Color(210, 169, 255), glow);
            pane = Color.Lerp(pane, sky, wash * (warm ? .39f : .44f) * (1 - .17f * lamp));
            pane = Color.Lerp(pane, new Color(231, 195, 255), wisp * .21f);
        }
        if (v < .42f && (u + v * .7f is > -.60f and < -.50f or > -.43f and < -.40f))
            pane = Color.Lerp(pane, new Color(218, 205, 198), .14f);
        if (v > .78f && seed % 3 == 0 && u > .47f - (v - .78f) * 2.5f)
            pane = Color.Lerp(pane, shadow, .28f);
        return Color.Lerp(shadow, pane, .50f + rim * .50f);
    }

    private void Slot(int x, int sill, int r, int h, bool glow, bool shutters, bool arch = true, float? group = null)
    {
        int y = sill - h;
        int seed = (id * 137 + x * 5 + r * 11) % 47;
        float offset = group ?? ((seed % 7 - 3) * .086f);
        Color frame = glow ? new Color(91, 66, 77) : new Color(55, 57, 84);
        void Shape(int cx, int end, int radius, int size, Color c)
        {
            if (arch)
                Arch(cx, end, radius, size, c);
            else
                Rect(cx - radius, end - size, 2 * radius + 1, size, c);
        }
        if (glow)
            Spill(x, sill - h / 3, h / 2 + 13, .18f);
        Shape(x - 1, sill + 2, r + 6, h + 8, new(245, 218, 191));
        Shape(x + 1, sill + 2, r + 4, h + 6, new(180, 139, 129));
        Shape(x, sill, r + 2, h + 3, new(139, 112, 121));
        Shape(x + 2, sill, r, h - 1, new(79, 65, 86));
        Shape(x + 3, sill - 1, r - 2, h - 5, frame);
        int transom = arch ? r + 2 : 9;
        int inner = r - 3;
        for (int i = -inner; i <= inner; i++)
        {
            int drop = arch ? inner - (int)MathF.Sqrt(inner * inner - i * i) : 0;
            for (int j = 6 + drop; j < h - 2; j++)
            {
                Color glass = Pane(i / (float)inner, (j - 5f) / (h - 7), glow, offset, seed);
                if (j < drop + 10 || i < 2 - inner)
                    glass = Color.Lerp(glass, frame, .48f);
                Rect(x + 3 + i, y + j, 1, 1, glass);
            }
        }
        if (r > 12)
        {
            Rect(x + 1, y + 4, 3, h - 4, frame);
            Rect(x + 1, y + 5, 1, h - 8, glow ? new(160, 112, 92) : new(107, 103, 123));
            Rect(x - r + 3, y + transom, 2 * r - 1, 3, frame);
            if (arch && r > 17)
            {
                Line(x + 2, y + transom, x - r + 8, y + transom - 10, frame, 2);
                Line(x + 2, y + transom, x + r - 4, y + transom - 10, frame, 2);
            }
        }
        if (shutters)
        {
            Color blue = Color.Lerp(Joinery(id), Mauve, .25f);
            int shutterHeight = h - transom;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int w = sign == 1 ? r - 1 : r * 3 / 4;
                int leftEdge = sign == 1 ? x + r + 4 : x - r - w - 3;
                Rect(leftEdge + 4, y + transom + 5, w + 2, shutterHeight, new(156, 124, 128));
                Rect(leftEdge, y + transom, w, shutterHeight, new(79, 66, 89));
                Rect(leftEdge + 1, y + transom + 1, w - 2, shutterHeight - 3, blue);
                Rect(leftEdge + 1, y + transom + 1, 1, shutterHeight - 3, Color.Lerp(blue, Chalk, .33f));
                for (int j = 4; j < shutterHeight - 3; j += 4)
                {
                    Rect(leftEdge + 3, y + transom + j, w - 6, 2, Color.Lerp(blue, Deep, .40f));
                    Rect(leftEdge + 3, y + transom + j + 2, w - 6, 1, Color.Lerp(blue, Chalk, .20f));
                }
            }
        }
        Rect(x - r - 4, sill + 4, r * 2 + 16, 5, new(172, 130, 126));
        Rect(x - r - 7, sill, r * 2 + 15, 6, new(233, 196, 170));
        Rect(x - r - 7, sill, r * 2 + 15, 2, glow ? new(249, 219, 174) : new(225, 200, 187));
        Rect(x - r - 7, sill + 4, r * 2 + 15, 2, new(208, 165, 144));
    }

    private void Round(int cx, int cy, int r)
    {
        Disc(cx - 2, cy - 2, r + 6, new(241, 214, 189));
        Disc(cx + 1, cy, r + 4, new(184, 134, 114));
        Disc(cx, cy, r + 2, new(102, 78, 92));
        Disc(cx, cy, r, new(78, 73, 98));
        int a = r - 3;
        for (int j = -a; j <= a; j++)
            for (int i = -a; i <= a; i++)
            {
                if (i * i + j * j > a * a)
                    continue;
                Rect(cx + 1 + i, cy + 1 + j, 1, 1, Pane(i / (float)a, .5f + j / (2f * a), false, 0, id + cx));
            }
        Line(cx, cy - r, cx, cy + r, new(68, 65, 86), 2);
        Line(cx - r, cy, cx + r, cy, new(68, 65, 86), 2);
    }

    private void Rail(int cx, int s, int w, bool flower)
    {
        int a = cx - w / 2;
        Rect(a + 4, s + 4, w, 11, new(148, 113, 127));
        Rect(a, s, w, 7, Chalk);
        Rect(a, s + 5, w, 3, new(199, 154, 142));
        for (int k = 9; k < w - 4; k += 24)
        {
            Rect(a + k, s + 8, 6, 10, Brass);
            Line(a + k, s + 8, a + k + 6, s + 13, Gold, 2);
        }
        for (int k = 2; k < w; k += 8)
        {
            Rect(a + k, s - 19, 2, 19, Deep);
            Rect(a + k, s - 11, 3, 3, Iron);
        }
        Rect(a, s - 20, w, 3, Deep);
        Rect(a, s - 20, w, 1, Blue);
        Rect(a, s - 4, w, 2, Deep);
        if (flower)
        {
            Rect(a + 6, s - 16, 34, 10, Clay);
            for (int k = 0; k < 6; k++)
                Blossom(a + 9 + k * 6, s - 16 - (k > 0 ? 5 : 0), 7, true);
            for (int j = 1; j <= 4; j++)
                Blossom(a + 6 + j, s - 16 + j * 8, 5, j < 3);
        }
    }

    private void Vines(int x, int y, int length)
    {
        for (int j = 0; j < length; j += 7)
            Blossom(x + (int)(Math.Sin(j * .1) * 6), y + j, Math.Max(4, 12 - j / 9), j % 3 != 1);
        for (int i = 0; i < 6; i++)
            Blossom(x + 8 * i, y + 5 + (i % 3) * 4, 8, true);
    }

    private void Bay(int cx, int sill, int count, int radius, int height, bool lit, bool flowers)
    {
        int stride = 2 * radius + 13;
        for (int j = 0; j < count; j++)
        {
            int x = cx + (2 * j - count + 1) * stride / 2;
            int rise = j == 1 && count == 3 ? 8 : 0;
            // Keep the lamp off-centre and share its falloff across adjacent windows.
            float offset = lit ? (j - (count - 1) * .5f) * 1.12f + (id % 2 == 0 ? .39f : -.39f) : -.18f;
            Slot(x, sill, radius, height + rise, lit || j == 0, false, group: offset);
        }
        Rail(cx, sill, count * stride + 14, flowers);
    }

    // One layout per permanent street address, measured up from the doorstep.
    private void Openings()
    {
        int y = Height;
        switch (id)
        {
            case 0:
                Round(67, y - 53, 21);
                Round(129, y - 45, 10);
                Slot(door + 77, y - 29, 15, 48, false, true, false);
                Vines(22, eave - 11, 61);
                break;
            case 1:
                Shop(95, y);
                Slot(295, y - 25, 15, 46, true, true, false);
                Slot(265, y - 128, 20, 53, true, true, false);
                Slot(105, y - 141, 12, 40, false, false);
                Vines(9, eave - 9, 103);
                break;
            case 2:
                Bay(120, y - 18, 3, 20, 64, true, false);
                Slot(353, y - 26, 26, 52, false, true);
                Slot(64, y - 130, 16, 49, false, true, false);
                Slot(145, y - 115, 14, 55, true, true, false);
                Bay(315, y - 107, 3, 18, 62, false, true);
                Vines(397, eave - 34, 132);
                break;
            case 3:
                Slot(58, y - 26, 10, 48, true, false);
                Slot(195, y - 27, 11, 49, true, false);
                Bay(116, y - 106, 2, 18, 70, false, false);
                Medallion(115, y - 233, 39);
                break;
            case 4:
                Shop(102, y);
                Bay(317, y - 20, 2, 17, 56, false, !HarborSystem.CompactQuay);
                Bay(113, y - 109, 2, 24, 70, false, true);
                Slot(311, y - 129, 15, 47, true, true, false);
                Vines(242, eave - 32, 83);
                Vines(19, eave - 13, 155);
                break;
            case 5:
                Round(58, y - 58, 20);
                Slot(203, y - 23, 12, 34, true, false);
                break;
            case 6:
                Slot(55, y - 26, 15, 54, false, true);
                Slot(131, y - 15, 13, 64, true, false);
                Slot(298, y - 18, 18, 58, true, false);
                Medallion(117, y - 145, 46);
                Bay(277, y - 106, 2, 24, 90, false, false);
                break;
            case 7:
                Bay(349, y - 20, 3, 20, 66, true, false);
                Slot(149, y - 20, 16, 42, true, true, false);
                Bay(204, y - 110, 3, 24, 80, true, true);
                Slot(418, y - 135, 13, 37, false, true);
                Vines(83, eave - 49, 147);
                break;
            case 8:
                Round(139, y - 56, 23);
                Bay(359, y - 21, 3, 17, 50, false, false);
                Slot(169, y - 123, 19, 62, true, true, false);
                Slot(253, y - 122, 15, 61, true, true, false);
                Round(395, y - 136, 25);
                break;
            case 9:
                Slot(94, y - 21, 14, 45, true, true);
                Round(281, y - 49, 24);
                Slot(168, y - 128, 16, 51, true, true, false);
                Slot(248, y - 130, 12, 46, false, false, false);
                break;
            case 10:
                Shop(108, y);
                Slot(315, y - 16, 25, 70, false, true);
                Vines(363, eave - 11, 52);
                break;
            case 11:
                Round(86, y - 45, 18);
                Slot(257, y - 19, 18, 56, true, true, false);
                Round(125, y - 144, 26);
                Slot(245, y - 125, 17, 51, true, true, false);
                break;
            case 12:
                Slot(129, y - 20, 23, 62, false, true);
                Slot(379, y - 19, 23, 62, false, true);
                Bay(267, y - 108, 3, 27, 79, true, true);
                Vines(410, eave - 14, 70);
                break;
            case 13:
                Slot(71, y - 26, 11, 50, false, false);
                Round(216, y - 49, 16);
                Bay(145, y - 113, 2, 21, 62, false, true);
                break;
        }
        if (house.Side >= 5)
            Slot(house.SideOnRight ? (right + Width) / 2 : left / 2, y - 26, 7, 36, false, false, false);
    }
}
