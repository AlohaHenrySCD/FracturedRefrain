using System;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.Harbor;

internal static partial class HarborCity
{
    internal const int Tier = 36;
    internal static readonly (int Left, int Right, int Floor, int Bays)[] Galleries =
    [
        (2895, 3470, Ground - Tier, 14), (2958, 3314, Ground - 2 * Tier, 9),
        (3083, 3272, Ground - 3 * Tier, 5)
    ];
    internal static readonly (int X, int Floor, int Direction)[] Flights =
    [
        (2920, Ground, 1), (3088, Ground, 1), (3208, Ground, 1), (3274, Ground, 1),
        (3025, Ground, -1), (3192, Ground, -1), (3461, Ground, -1),
        (2966, Ground - Tier, 1), (3049, Ground - Tier, 1), (3132, Ground - Tier, 1),
        (3349, Ground - Tier, -1), (3047, Ground - 2 * Tier, 1), (3308, Ground - 2 * Tier, -1)
    ];

    private static void Streets()
    {
        // A continuous low road under the viaduct. The two upper galleries
        // approach the beacon court from opposite ends of the market.
        foreach (var gallery in Galleries)
            Bridge(gallery.Left, gallery.Right, gallery.Floor, gallery.Bays);
        Beacon(3156);
        Beacon(3244);
        Orrery(3200, 814);

        for (int i = 0; i < 6; i++)
            Stall(2929 + i * 22, Ground, i);
        for (int i = 0; i < 4; i++)
            Stall(3260 + 22 * i, Ground, i + 2);
        Stall(3101, Ground, 2);
        Stall(3123, Ground, 1);
        Stall(2975, Ground - 36, 0);
        Stall(3065, Ground - 36, 3);
        Stall(3287, Ground - 36, 1);

        Swag(2853, 2901, Ground - 25);
        Swag(2953, 2997, Ground - 68);
        Swag(3047, 3102, Ground - 59);
        Swag(3156, 3244, Ground - 31);
        Swag(3156, 3244, Ground - 68);
        Swag(3156, 3244, Ground - 162);
        Swag(3307, 3345, Ground - 66);
        Swag(3467, 3512, Ground - 52);
        Slipway();

        foreach (int x in new[] { 2864, 2917, 3052, 3089, 3178, 3222, 3338, 3389, 3452, 3508, 3592 })
        {
            Panel(x, Ground - 8, x, Ground - 1, Brass);
            Lantern(x, Ground - 9);
        }

        foreach (var flight in Flights)
            Stairs(flight.X, flight.Floor, flight.Direction, Tier);
    }

    private static void Bridge(int left, int right, int y, int bays)
    {
        for (int span = 0; span < bays; span++)
        {
            int a = left + (right - left) * span / bays;
            int b = left + (right - left) * (span + 1) / bays;
            for (int x = a; x <= b; x++)
            {
                double t = (x - a) * 2.0 / (b - a) - 1;
                int rise = (int)(16 * Math.Sqrt(1 - t * t));
                bool support = x - a < 3 || b - x < 3;
                int end = support ? y + 35 : y + 22 - rise;
                Panel(x, y + 1, x, end, Limestone);
                Wall(x, y + 1, Chalk);
                Wall(x, y + 2, Brass);
                if (!support)
                {
                    Wall(x, end, Gilt);
                    Wall(x, end - 1, Chalk);
                }
                else if (x == a || x == b)
                    Panel(x, y + 4, x, end, Chalk);
            }
            int middle = (a + b) / 2;
            Panel(middle, y + 4, middle, y + 10, Brass);
            Lantern(middle, y + 11);
        }
        Balcony(left, right, y);
    }

    private static void Beacon(int x)
    {
        const int lamp = 814;
        for (int y = lamp + 12; y < Ground; y++)
        {
            int radius = 9 + (y - lamp) / 26;
            Panel(x - radius, y, x + radius, y, Limestone);
            for (int side = -1; side <= 1; side += 2)
            {
                Wall(x + side * radius, y, Slate);
                Wall(x + side * (radius - 1), y, Chalk);
                Wall(x + side * (radius - 2), y, Brass);
            }
            if ((Ground - y) % 36 is 1 or 2 or 3)
                Panel(x - radius - 2, y, x + radius + 2, y, (Ground - y) % 36 == 2 ? Gilt : Teal);
        }
        for (int i = 1; i <= 12; i++)
        {
            int floor = Ground - (i - 1) * 18;
            Window(x, floor - 3, i % 2 == 0 ? Star : Amber);
            if (i >= 7)
            {
                Balcony(x - 12, x + 12, floor);
                int side = i % 2 == 0 ? -1 : 1;
                Stairs(x - 9 * side, floor, side, 18);
            }
        }
        Balcony(x - 14, x + 14, lamp + 14);
        Panel(x - 12, lamp - 11, x + 12, lamp + 13, WallID.BlueStarryGlassWall);
        for (int dx = -12; dx <= 12; dx += 6)
            Panel(x + dx, lamp - 11, x + dx, lamp + 13, Gilt);
        for (int dx = -14; dx <= 14; dx++)
        {
            int roof = lamp - 13 - (14 - Math.Abs(dx)) * 3 / 2;
            Panel(x + dx, roof, x + dx, lamp - 12, dx % 6 == 0 ? Brass : Teal);
            Wall(x + dx, roof, Halo);
            Wall(x + dx, lamp + 12, Gilt);
        }
        for (int dy = -9; dy <= 9; dy++)
        {
            int half = (10 - Math.Abs(dy)) / 2;
            Panel(x - half, lamp + dy, x + half, lamp + dy, Amber);
            if (half > 0)
                Panel(x - half + 1, lamp + dy, x + half - 1, lamp + dy, Star);
        }
        Sconce(x, lamp, TorchID.White);
        Spire(x, lamp - 34, 13, Garnet);
    }

    private static void Orrery(int x, int y)
    {
        // Two gold hoops suspend an eight-pointed star between the lanterns.
        for (int side = -1; side <= 1; side += 2)
        {
            Stroke(x + side * 32, y - 13, x + side * 23, y - 19, Gilt);
            Stroke(x + side * 32, y + 12, x + side * 22, y + 20, Brass);
        }
        for (int i = -31; i <= 31; i++)
        for (int j = -31; j <= 31; j++)
        {
            double radius = Math.Sqrt(i * i + j * j);
            if (radius is >= 29 and <= 31 or >= 24 and <= 25.3)
                Wall(x + i, y + j, radius > 30 ? Amber : Gilt);
            int a = Math.Abs(i), b = Math.Abs(j);
            if (a + b * 4 <= 21 || b + a * 4 <= 23)
                Wall(x + i, y + j, a + b * 5 <= 18 || b + a * 5 <= 20 ? Star : Halo);
            else if (Math.Abs(a - b) * 5 + a + b <= 23)
                Wall(x + i, y + j, Gilt);
        }
        for (int i = 0; i < 16; i++)
        {
            double a = i * Math.PI / 8;
            Disc(x + (int)Math.Round(Math.Cos(a) * 30), y + (int)Math.Round(Math.Sin(a) * 30),
                i % 4 == 0 ? 3 : 1, Star);
        }
        Disc(x, y, 5, Gilt);
        Disc(x, y, 3, Star);
        Sconce(x, y, TorchID.White);
    }

    private static void Swag(int left, int right, int y)
    {
        for (int i = 0; i <= right - left; i++)
        {
            int height = y + (int)(8 * Math.Sin(Math.PI * i / (right - left)));
            Wall(left + i, height, Brass);
            if (i % 12 == 6)
                Lantern(left + i, height + 2);
            else if (i % 12 is 0 or 1 or 11)
                Panel(left + i, height + 1, left + i, height + (i % 12 == 0 ? 4 : 2),
                    (i + 1) / 12 % 2 == 0 ? Garnet : SeaBlue);
        }
    }

    private static void Awning(int x, int y, int radius, Finish stripe)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            int fold = (dx + radius) % 4;
            int sag = 2 - Math.Abs(dx) * 2 / radius;
            Panel(x + dx, y - 4 + sag, x + dx, y + sag - (fold is 0 or 3 ? 1 : 0),
                (dx + radius) % 8 < 4 ? stripe : Linen);
            Wall(x + dx, y - 5 + sag, Gilt);
        }
    }

    private static void Stall(int x, int y, int variant)
    {
        Finish stripe = (variant % 4) switch { 0 => Teal, 1 => Garnet, 2 => SeaBlue, _ => Rose };
        Panel(x - 7, y - 12, x - 7, y - 1, Timber);
        Panel(x + 7, y - 12, x + 7, y - 1, Timber);
        Panel(x - 6, y - 3, x + 6, y - 1, WallID.Planked);
        Panel(x - 6, y - 3, x + 6, y - 3, Gilt);
        for (int i = -1; i <= 1; i++)
            Disc(x + 3 * i, y - 5, 1, i == 0 ? Amber : stripe);
        Awning(x, y - 11, 9, stripe);
        Sconce(x - 7, y - 7);
        Sconce(x + 7, y - 7);
    }

    private static void Slipway()
    {
        // Working crane with a suspended hook, behind the ribs of the ship.
        const int x = 3515, y = Ground;
        Panel(x - 2, y - 63, x + 2, y - 1, Timber);
        for (int h = 0; h <= 56; h += 8)
            Stroke(x - 2, y - h - 7, x + 2, y - h - 1, Copper);
        Panel(x - 6, y - 56, x + 39, y - 54, Copper);
        Stroke(x, y - 65, x + 39, y - 56, Brass);
        Stroke(x, y - 65, x - 6, y - 56, Brass);
        Stroke(x + 2, y - 38, x + 18, y - 54, Timber);
        Panel(x + 38, y - 54, x + 38, y - 37, Brass);
        Disc(x + 38, y - 54, 2, Gilt);
        Disc(x + 38, y - 36, 2, Copper);
        Panel(x + 36, y - 38, x + 37, y - 36, WallID.None);
        for (int dx = -39; dx <= 39; dx++)
        {
            int col = 3558 + dx;
            int bottom = y - 3 - dx * dx / 100;
            int deck = y - 17 - dx * dx / 250;
            Panel(col, deck, col, bottom, dx % 7 == 0 ? Copper : Timber);
            Wall(col, bottom, Slate);
            Wall(col, deck, Gilt);
            Wall(col, deck + 1, Teal);
            if (dx % 7 == 0 && Math.Abs(dx) < 34)
            {
                Panel(col, bottom + 1, col, y - 1, WallID.Planked);
                Disc(col, deck + 4, 1, Amber);
            }
        }
        Balcony(3529, 3587, y - 17);
        Stairs(3512, y, 1, 17);
        Panel(3570, y - 73, 3571, y - 17, Timber);
        Stroke(3571, y - 62, 3596, y - 23, Brass);
        Stroke(3570, y - 47, 3530, y - 20, Brass);
        for (int i = 0; i <= 25; i++)
        {
            int bulge = (int)(6 * Math.Sin(Math.PI * i / 25));
            Panel(3573 + bulge, y - 57 + i, 3574 + i / 2 + bulge, y - 57 + i, i is 6 or 7 or 8 ? Teal : Linen);
        }
        Spire(3570, y - 70, 11, Garnet);

        int berth = Berth.X;
        for (int side = -1; side <= 1; side += 2)
        {
            Panel(berth + side * 5, y - 10, berth + side * 5, y - 1, Gilt);
            Lantern(berth + side * 5, y - 10);
        }
        Panel(berth - 3, y - 9, berth + 3, y - 1, Slate);
        Stroke(berth, y - 3, berth, y - 8, Star);
        Stroke(berth - 2, y - 5, berth, y - 3, Star);
        Stroke(berth + 2, y - 5, berth, y - 3, Star);
        Wall(berth - 1, y - 7, Halo);
        Wall(berth + 1, y - 7, Halo);
    }
}
