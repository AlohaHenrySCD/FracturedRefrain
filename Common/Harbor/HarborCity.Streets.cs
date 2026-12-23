using System;
using FracturedRefrain.Content.Tiles.Harbor;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.Harbor.HarborMap;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborCity
{
    internal const int Tier = 36;

    internal static ReadOnlySpan<(int Left, int Right, int Floor, int Bays)> Galleries =>
        HarborSystem.CompactQuay ? QuayGalleries : OldGalleries;
    internal static ReadOnlySpan<(int X, int Floor, int Direction)> Flights =>
        HarborSystem.CompactQuay ? QuayFlights : OldFlights;

    private static readonly (int, int, int, int)[] QuayGalleries =
    [
        (2946, 3384, Ground - Tier, 11), (3013, 3304, Ground - 2 * Tier, 7),
        (3077, 3259, Ground - 3 * Tier, 4)
    ];
    private static readonly (int, int, int)[] QuayFlights =
    [
        (3035, Ground, 1), (3106, Ground, 1), (3203, Ground, -1), (3325, Ground, -1),
        (3096, Ground - Tier, 1), (3202, Ground - Tier, -1),
        (3095, Ground - 2 * Tier, 1), (3244, Ground - 2 * Tier, -1)
    ];

    private static readonly (int, int, int, int)[] OldGalleries =
    [
        (2895, 3470, Ground - Tier, 14), (2958, 3314, Ground - 2 * Tier, 9),
        (3083, 3272, Ground - 3 * Tier, 5)
    ];
    private static readonly (int, int, int)[] OldFlights =
    [
        (2920, Ground, 1), (3088, Ground, 1), (3208, Ground, 1), (3274, Ground, 1),
        (3025, Ground, -1), (3192, Ground, -1), (3461, Ground, -1),
        (2966, Ground - Tier, 1), (3049, Ground - Tier, 1), (3132, Ground - Tier, 1),
        (3349, Ground - Tier, -1), (3047, Ground - 2 * Tier, 1), (3308, Ground - 2 * Tier, -1)
    ];

    private void Streets()
    {
        // A continuous low road under the viaduct. The two upper galleries
        // approach the beacon court from opposite ends of the market.
        foreach (var gallery in Galleries)
            Bridge(gallery.Left, gallery.Right, gallery.Floor, gallery.Bays);
        Beacon(3156);
        Beacon(3244);
        Orrery(3200, 814);

        Swag(3156, 3244, Ground - 162);
        Swag(3156, 3244, Ground - 126);
        void TimberDeck(int x, int y)
        {
            if (wallPlan != null)
                return;
            Platform(x, y);
            Main.tile[x, y].TileFrameY = 0;
        }
        for (int x = PierStart; x <= PierEnd; x++)
            TimberDeck(x, Ground);
        // Swimmers without wings can surface through the lower landing, then
        // jump back onto the pier at either end without a grappling hook.
        foreach (int left in new[] { PierStart, PierEnd - 7 })
        for (int x = left; x < left + 8; x++)
        {
            TimberDeck(x, Sea - 1);
            TimberDeck(x, Ground + 3);
        }

        foreach (int x in new[] { 2845, 2910, 2933 })
        {
            if (oldLamps)
            {
                Panel(x, Ground - 8, x, Ground - 1, Brass);
                OldLantern(x, Ground - 9);
            }
            else
                Stand<HarborLamppostTile>(x, torch: new(x, Ground - 9));
        }

        foreach (var flight in Flights)
            Stairs(flight.X, flight.Floor, flight.Direction, Tier);
    }

    private void Bridge(int left, int right, int y, int bays)
    {
        bool inset = HarborSystem.Terraced && !originalOutline;
        for (int span = 0; span < bays; span++)
        {
            int a = left + (right - left) * span / bays;
            int b = left + (right - left) * (span + 1) / bays;
            for (int x = a; x <= b; x++)
            {
                if (inset && (x == left || x == right))
                    continue;
                double t = (x - a) * 2.0 / (b - a) - 1;
                int rise = (int)(16 * Math.Sqrt(1 - t * t));
                bool support = x - a < 3 || b - x < 3;
                int end = support ? y + (inset ? Tier - 2 : Tier - 1) : y + 22 - rise;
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
            if (oldLamps)
            {
                Panel(middle, y + 4, middle, y + 10, Brass);
                OldLantern(middle, y + 11);
            }
            else
                HangStar(middle, y + 4, y + 11);
        }
        // The arcade starts below the railing. Keep the walkable deck.
        if (inset)
        {
            for (int x = left; x <= right; x++)
                Platform(x, y);
        }
        else
            Balcony(left, right, y);
    }

    private void Beacon(int x)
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
                Panel(x - radius - 2, y, x + radius + 2, y, (Ground - y) % 36 == 2 ? Gilt : Shingles);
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
            Panel(x + dx, roof, x + dx, lamp - 12, dx % 6 == 0 ? Brass : Shingles);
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

    private void Orrery(int x, int y)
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

    private void Swag(int left, int right, int y)
    {
        for (int i = 0; i <= right - left; i++)
        {
            int height = y + (int)(8 * Math.Sin(Math.PI * i / (right - left)));
            Wall(left + i, height, Brass);
            if (i % 12 == 6)
            {
                int x = left + i;
                if (oldLamps)
                    OldLantern(x, height + 2);
                else
                {
                    // A dark pennant gives the lamp full backing between the two towers.
                    Panel(x - 1, height + 1, x + 1, height + 3, Shingles);
                    HangStar(x, height + 1, height + 2);
                }
            }
            else if (i % 12 is 0 or 1 or 11)
                Panel(left + i, height + 1, left + i, height + (i % 12 == 0 ? 4 : 2),
                    (i + 1) / 12 % 2 == 0 ? Garnet : SeaBlue);
        }
    }
}
