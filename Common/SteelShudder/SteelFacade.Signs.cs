namespace FracturedRefrain.Common.SteelShudder;

internal sealed partial class SteelFacade
{
    // Street lettering is part of the local scenery. Draw strokes on a 12-unit grid
    // so the light boxes stay legible without a client font or a locale dependency.
    private void Sign(int tile, int y, string label, int color)
    {
        int x = tile * 8, h = label.Length * 30 + 8;
        if (!Visible(x - 40, 80))
            return;
        Box(x - 20, y - 3, 40, h + 6, Shade);
        Box(x - 18, y - 1, 36, h + 2, LampColor);
        Box(x - 16, y + 1, 32, h - 2, color);
        for (int i = 0; i < label.Length; i++)
        {
            int top = y + h - 6 - 30 * i;
            void Pen(int a, int b, int c, int d) =>
                Line(x - 12 + a * 2, top - b * 2, x - 12 + c * 2, top - d * 2, 0xfff9bd, 2);
            void Frame(int l, int t, int r, int b)
            {
                Pen(l, t, r, t); Pen(l, b, r, b);
                Pen(l, t, l, b); Pen(r, t, r, b);
            }
            void Rice()
            {
                Pen(2, 0, 2, 12); Pen(0, 5, 4, 5);
                Pen(0, 1, 1, 3); Pen(4, 1, 3, 3);
                Pen(2, 5, 0, 10); Pen(2, 6, 4, 8);
            }
            switch (label[i])
            {
                case '炒':
                    Pen(0, 3, 0, 6); Pen(2, 0, 2, 8); Pen(4, 3, 2, 5);
                    Pen(2, 7, 0, 12); Pen(2, 8, 4, 11); Pen(8, 0, 8, 7);
                    Pen(6, 2, 4, 6); Pen(10, 2, 12, 5); Pen(11, 6, 8, 10); Pen(8, 10, 4, 12);
                    break;
                case '河':
                    Pen(0, 0, 2, 2); Pen(0, 4, 2, 5); Pen(0, 12, 2, 8);
                    Pen(4, 1, 12, 1); Frame(4, 4, 8, 9); Pen(11, 1, 11, 12); Pen(9, 12, 11, 12);
                    break;
                case '粉':
                    Rice(); Pen(7, 0, 5, 5); Pen(9, 0, 12, 5); Pen(5, 6, 11, 6);
                    Pen(7, 6, 5, 12); Pen(11, 6, 10, 12); Pen(8, 12, 10, 12);
                    break;
                case '糖':
                    Rice(); Pen(5, 2, 12, 2); Pen(8, 0, 9, 1); Pen(5, 2, 5, 10);
                    Pen(6, 4, 11, 4); Pen(6, 6, 12, 6); Pen(6, 8, 11, 8); Pen(11, 4, 11, 8);
                    Pen(8, 3, 8, 8); Frame(7, 10, 11, 12);
                    break;
                case '水':
                    Pen(6, 0, 6, 12); Pen(4, 12, 6, 12); Pen(0, 4, 4, 4);
                    Pen(4, 4, 3, 7); Pen(3, 7, 0, 10); Pen(6, 3, 9, 8); Pen(9, 8, 12, 10); Pen(8, 5, 11, 2);
                    break;
                case '电':
                    Frame(1, 2, 10, 8); Pen(1, 5, 10, 5); Pen(5, 0, 5, 11);
                    Pen(5, 11, 12, 11); Pen(12, 9, 12, 11);
                    break;
                case '子':
                    Pen(1, 1, 10, 1); Pen(10, 1, 6, 4); Pen(6, 4, 6, 12);
                    Pen(0, 6, 12, 6); Pen(4, 12, 6, 12);
                    break;
                case '福':
                    Pen(1, 0, 2, 1); Pen(0, 3, 4, 3); Pen(4, 3, 0, 8);
                    Pen(2, 6, 2, 12); Pen(2, 6, 4, 8); Pen(5, 1, 12, 1);
                    Frame(6, 3, 11, 5); Frame(5, 7, 12, 12); Pen(8, 7, 8, 12); Pen(5, 9, 12, 9);
                    break;
                case '田':
                    Frame(1, 1, 11, 11); Pen(6, 1, 6, 11); Pen(1, 6, 11, 6);
                    break;
            }
            if (Night)
                Glow(x, top - 12, 28, 0xffb151, .21f);
        }
    }
}
