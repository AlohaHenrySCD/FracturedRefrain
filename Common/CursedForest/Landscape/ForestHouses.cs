using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Terraria;
using Terraria.ID;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void Walkway()
    {
        // Leave the two vine ends projecting above the floor of the gallery.
        Clear(Hollow + 9, Altar + 18, Canopy - 10, Canopy);
        Platform(Hollow - 8, Altar + 18, Canopy);

        Lodge(Hollow + 97, Canopy, 14, false, false);
        foreach ((int a, int b) in new[] { (608, 637), (637, 669), (705, 726), (748, 773) })
            Bridge(a, b, Canopy);
        foreach (int x in new[] { 782, 799, 815, 832 })
            Pendant(x, Canopy - 10, x % 4 + 2, 0);
        HangingDeck(631, 336, 8);
        HangingDeck(715, 340, 9);
        HangingDeck(754, 332, 7);

        // Intermediate landings let an unwinged player return to the bridge.
        for (int i = 1; i <= 4; i++)
        {
            Step(617 + i, Canopy + i * 4);
            Step(729 - i, Canopy + i * 4);
            Step(765 - i, Canopy + i * 4);
            Step(710 + 5 * i, Canopy - i * 4);
        }
        for (int i = 1; i < 4; i++)
            Step(753 - i, Canopy - i * 4);
        Random rng = new(499);
        Limb(Heart - 6, Canopy - 27, -82, 12, 4, true, rng);
        Lookout(735, 304, 10, 277);
        // Two projecting limbs above the canopy path.
        for (int i = Hollow + 7; i <= 648; i++)
        {
            int y = 305 - (648 - i) / 8;
            for (int j = y - 2; j <= y; j++)
                Block(i, j, Bark);
        }
        Prop<ForestMantle>(633, 308);
        Prop<ForestMantle>(621, 307, 1);
        Prop<ForestTangle>(611, 307);
        Spray(628, 299, 12, false, rng);
        Spring();
    }

    private static void Platform(int left, int right, int y)
    {
        for (int x = left; x <= right; x++)
            Block(x, y, Deck);
    }

    private static void Step(int center, int y)
    {
        Platform(center - 2, center + 2, y);
        Prop<ForestBracket>(center, y + 4, center % 2);
    }

    private static void HangingDeck(int x, int y, int radius)
    {
        Lookout(x, y, radius, Canopy + 1);
        Prop<ForestCupboard>(x - 3, y);
        Prop<ForestFern>(x + 3, y, 2);
        Pendant(x + 2, y + 1, 2, 0);
    }

    private static void Lookout(int x, int y, int radius, int anchor = 0)
    {
        Platform(x - radius, x + radius, y);
        foreach (int side in new[] { -1, 1 })
        {
            int edge = x + side * (radius - 1);
            int start = anchor;
            if (anchor == 0)
            {
                start = y - 4;
                while (start > y - 45 && !Main.tile[edge, start].HasTile && Main.tile[edge, start].WallType == WallID.None)
                    start--;
                if (start == y - 45)
                {
                    Pillar(edge, y + 1, Surface(edge));
                    start = y;
                }
            }
            for (int j = start; j < y; j++)
                Prop<ForestStay>(edge, j + 1);
            Prop<ForestBracket>(edge - side, y + 4, side == 1 ? 1 : 0);
        }
        Post(x - radius + 2, y, 4);
    }

    private static void Bridge(int left, int right, int floor)
    {
        Post(left, floor, 8);
        Post(right, floor, 8);
        int length = right - left;
        int Sag(int i) => floor - 6 + (int)(i * (length - i) * 13.0 / (length * length));
        for (int i = 1; i < length; i++)
        {
            int x = left + i;
            int cable = Sag(i);
            // Endpoints meet the high, middle or low edge of the next cell.
            int style = 1 + (Sag(i - 1) - cable + 1) * 3 + (Sag(i + 1) - cable + 1);
            Prop<ForestStay>(x, cable + 1, style + (i % 5 == 0 ? 9 : 0));
            if (i % 5 == 0)
                for (int y = cable + 1; y < floor; y++)
                    Prop<ForestStay>(x, y + 1);
        }
        Pendant((left + right) / 2, floor + 1, 2, 0);
    }

    private static void Spring()
    {
        ushort opal = TileOf<ForestOpal>(), glaze = TileOf<ForestGlaze>();
        for (int dx = -14; dx <= 14; dx++)
        {
            int x = Altar + dx, width = Math.Abs(dx);
            int rise = 16 - dx * dx / 28;
            for (int y = Canopy - rise; y <= Canopy + 3; y++)
                Wall(x, y, width >= 11 ? WallOf<ForestMasonry>() : WallOf<ForestNacre>());
            Block(x, Canopy - rise, opal);
            Block(x, Canopy - rise - 1, glaze);
            if (width is 10 or 13)
                Pillar(x, Canopy - rise + 1, Canopy, 1);
            for (int dy = 0; dy <= 5 - width / 5; dy++)
            {
                if (width <= 5 && dy < 3)
                {
                    Main.tile[x, Canopy + dy].ClearTile();
                    Water(x, Canopy + dy);
                }
                else
                    Block(x, Canopy + dy, dy == 5 - width / 5 ? glaze : opal);
            }
        }
        Prop<ForestRosette>(Altar, Canopy - 5);
        Prop<ForestGable>(Altar, Canopy - 17, 1);
        foreach (int side in new[] { -1, 1 })
        {
            Prop<ForestFrieze>(Altar + side * 7, Canopy - 6, 1);
            Pendant(Altar + side * 7, Canopy - 14, 3, 1);
            Post(Altar + side * 7, Canopy, 4, 1);
            Prop<ForestBanner>(Altar + side * 9, Canopy + 10, 1);
        }
    }

    private static void SetSpringWater(bool full)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        byte amount = full ? byte.MaxValue : (byte)0;
        bool changed = false;
        for (int x = Altar - 5; x <= Altar + 5; x++)
            for (int y = Canopy; y < Canopy + 3; y++)
            {
                Tile t = Main.tile[x, y];
                changed |= t.LiquidAmount != amount;
                t.LiquidAmount = amount;
            }
        if (changed && Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, Altar - 5, Canopy, 11, 3);
    }

    private static void Hamlet()
    {
        Lodge(Village - 43, Floor, 19, false, true);
        Lodge(Village + 43, Floor, 21, true, true);
        Platform(Village - 24, Village + 22, Floor - 10);
        Bridge(Village - 20, Village, Floor - 10);
        Bridge(Village, Village + 19, Floor - 10);
        foreach (int side in new[] { -1, 1 })
        {
            Post(Village + side * 18, Floor, 7);
            Pillar(Village + side * 14, Floor - 9, Floor);
            Prop<ForestBracket>(Village + side * 12, Floor - 6, side == 1 ? 1 : 0);
            Prop<ForestIdol>(Village + side * 9, Floor);
            Prop<ForestHearth>(Village + side * 5, Floor);
            for (int i = 1; i <= 4; i++)
                Step(Village + side * (62 + i * 4), Floor - 20 + 4 * i);
        }
        Lookout(338, 438, 8);
        Step(332, 442);
        Prop<ForestHearth>(338, Floor);
        Post(350, Floor, 7);
    }

    // The street level remains open. The woven lodge and tiled observatory
    // have separate upper workshops set back onto the first floor columns.
    private static void Lodge(int center, int floor, int radius, bool stepped, bool upper)
    {
        ushort beam = TileOf<ForestTimber>();
        int attic = floor - (upper ? 20 : 10);
        int half = stepped ? radius - 9 : upper ? radius - 5 : radius;
        int ridge = stepped ? center + 6 : center;
        for (int x = center - radius; x <= center + radius; x++)
        {
            if (upper)
                Block(x, floor, stepped ? TileOf<ForestRuins>() : beam);
            if (upper && Math.Abs(x - ridge) > half)
                Platform(x, x, floor - 10);
        }
        Room(center, floor, radius, stepped, false);
        if (upper)
            Room(ridge, floor - 10, half, stepped, true);
        if (stepped)
        {
            // The weaver uses the sunny terrace for dyeing and drying cloth.
            Prop<ForestIdol>(center - 16, floor - 10, 1);
            Prop<ForestLoom>(center - 10, floor - 10, 1);
            Prop<ForestFern>(center - 13, floor - 10);
            for (int x = center - 19; x < ridge - half; x++)
            {
                int height = 8 + (x - center + 19) / 4;
                Block(x, floor - 10 - height, TileOf<ForestGlaze>());
            }
            Pillar(center - 18, floor - 17, floor - 10, 1);
        }

        for (int dx = -half; dx <= half; dx++)
        {
            int x = ridge + dx, distance = half - Math.Abs(dx);
            int rise = stepped ? 2 * (distance / 3) : (distance * 7 + 3) / half;
            for (int y = attic - rise + 1; y < attic; y++)
                Wall(x, y, stepped ? WallOf<ForestMasonry>() : WallOf<ForestPlanks>());
            Block(x, attic, beam);
            Block(x, attic - rise, beam);
            Block(x, attic - rise - 1, stepped ? TileOf<ForestGlaze>() : TileOf<ForestThatch>());
        }
        if (stepped)
        {
            // Stepped copper roof with twin temple finials.
            foreach (int side in new[] { -1, 1 })
            {
                int finial = ridge + side * 5;
                Block(finial, attic - 6, beam);
                Block(finial, attic - 7, TileOf<ForestGlaze>());
                Prop<ForestGable>(finial, attic - 7, 1);
            }
        }
        else
            Prop<ForestGable>(center, attic - 8);
        foreach (int side in new[] { -1, 1 })
        {
            int x = ridge + side * (half - 2);
            Prop<ForestBanner>(x + side * 2, attic + 7, stepped ? 1 : 0);
            Prop<ForestBracket>(x - side * 2, attic + 4, side == 1 ? 1 : 0);
        }
    }

    private static void Room(int center, int floor, int radius, bool stone, bool upper)
    {
        int ceiling = floor - 10;
        for (int dx = 2 - radius; dx <= radius - 2; dx++)
        {
            int x = center + dx;
            for (int y = ceiling + 1; y < floor; y++)
                Wall(x, y, y < floor - 2 ? WallOf<ForestPlaster>() :
                    stone ? WallOf<ForestMasonry>() : WallOf<ForestPlanks>());
            if (!upper)
                Block(x, ceiling, Deck);
            if (Math.Abs(dx) == radius - 2 || Math.Abs(dx) == 4)
                Pillar(x, ceiling + 1, floor, stone ? 1 : 0);
        }
        Prop<ForestFrieze>(center, ceiling + 2, stone ? 1 : 0);
        if (!upper && radius >= 18)
        {
            Prop<ForestShield>(center + (stone ? 13 : -13), floor - 3, stone ? 1 : 0);
            Prop<ForestWindow>(center + (stone ? -14 : 14), floor - 4, stone ? 1 : 0);
        }
        int side = upper != stone ? -1 : 1;
        Prop<ForestWindow>(center + side * 7, floor - 3, stone ? 1 : 0);
        Prop<ForestBanner>(center - side * 7, floor - 3, stone ? 1 : 0);
        Pendant(center, ceiling + 2, 1, stone ? 1 : 0);
        if (upper)
        {
            Prop<ForestCot>(center + side * 7, floor, stone ? 1 : 0);
            if (stone)
            {
                Prop<ForestCupboard>(center, floor);
                Prop<ForestSpore>(center - 7, floor, 1);
            }
            else
            {
                Prop<ForestLoom>(center, floor);
                Prop<ForestFern>(center + 8, floor, 3);
            }
        }
        else
        {
            Prop<ForestFeast>(center, floor);
            Prop<ForestHearth>(center - side * 8, floor);
            Prop<ForestFern>(center + side * 8, floor);
            if (radius >= 18)
                Prop<ForestCupboard>(center - side * 13, floor);
        }
    }

    private static void Pillar(int x, int top, int floor, int style = 0)
    {
        for (int y = top; y < floor; y++)
            Prop<ForestPole>(x, y + 1, style * 3 + (y == top ? 1 : y == floor - 1 ? 2 : 0));
    }

    private static void Post(int x, int floor, int height, int style = 0)
    {
        Pillar(x, floor - height + 2, floor);
        Lantern(x, floor - height, style);
    }

    private static void Pendant(int x, int top, int length, int style)
    {
        for (int y = top; y < top + length; y++)
            Prop<ForestStay>(x, y + 1);
        Lantern(x, top + length, style);
    }

    private static void Lantern(int x, int y, int style = 0) => Prop<ForestLantern>(x, y + 2, style);
}
