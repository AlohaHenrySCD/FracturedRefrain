using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Terraria;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    internal static void BuildCrown()
    {
        // Peel the foreground back around the cable run. Retain the central
        // trunk for the return passage, and the old woods behind the sails.
        for (int x = 607; x <= 841; x++)
        {
            int bottom = x < 774 ? 349 : x < 830 ? 286 + Math.Abs(x - 806) / 5 : 320;
            for (int y = 204; y < bottom; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasTile)
                    continue;
                if (t.TileType == Bark || t.TileType == TileOf<ForestRind>())
                    Wall(x, y, WallOf<ForestOldGrowth>());
                else if (t.TileType == TileOf<ForestMaple>() || t.TileType == TileOf<ForestSumac>())
                    Wall(x, y, t.TileType == TileOf<ForestMaple>() ? WallOf<ForestLeaves>() : WallOf<ForestHaze>());
                t.ClearTile();
            }
        }

        WindChimney();
        FreightLine();
        WeaverHouse();
        HighCrossing();
        Mill();
        SpringPassage();
        for (int i = 0; i < ForestCrown.Sites.Length; i++)
        {
            var site = ForestCrown.Sites[i];
            Prop<WindKnot>(site.X, site.Y, i);
        }
    }

    internal static void ApplyCrown()
    {
        bool fight = ForestWorld.Fighting;
        void Switch(int x, int y, ushort type, bool hide)
        {
            Tile t = Main.tile[x, y];
            if (!t.HasTile || t.TileType != type)
                return;
            t.IsActuated = fight || hide;
            t.IsTileInvisible = hide;
        }

        // IsRope ignores actuators. The central express line has its own tile
        // type so deploying it cannot disable or enable ordinary climbing vines.
        ushort line = TileOf<ShuttleLine>();
        Main.tileRope[line] = ForestCrown.Lowered && !fight;
        for (int y = 315; y < 433; y++)
            Switch(Hollow, y, line, !ForestCrown.Lowered);
        // With the curse gone the shaft and footing are clear. The loom still
        // has to restring the handrails and hang the lamp over the catch deck.
        for (int x = Hollow - 8; x <= Hollow + 8; x++)
            Switch(x, 406, TileOf<ForestTimber>(), ForestCrown.Blowing || ForestWorld.Resolved);
        for (int x = 709; x <= 727; x++)
        {
            Switch(x, 320, Deck, !ForestCrown.Woven && !ForestWorld.Resolved);
            for (int y = 314; y < 320; y++)
                Switch(x, y, TileOf<ForestStay>(), !ForestCrown.Woven);
        }
        for (int y = 321; y <= 324; y++)
            Switch(718, y, y < 323 ? TileOf<ForestStay>() : TileOf<ForestLantern>(), !ForestCrown.Woven);
        for (int x = 779; x <= 781; x++)
            for (int y = 310; y < 320; y++)
                Switch(x, y, Bark, ForestCrown.Open);
        for (int x = Altar - 5; x <= Altar + 5; x++)
        {
            Switch(x, 319, TileOf<ForestOpal>(), ForestCrown.Open);
            for (int y = 315; y < 319; y++)
                Switch(x, y, TileOf<SpringLock>(), ForestCrown.Open);
            for (int y = 306; y < 315; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile && t.TileType == TileOf<ForestRosette>())
                    t.IsActuated = fight || !ForestCrown.Open;
            }
        }
    }

    // Branches are solid timber. The short links here connect the old trunks
    // to the load-bearing members without covering the decks or their rigging.
    private static void Fork(int ax, int ay, int bx, int by, int radius)
    {
        int length = Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay));
        for (int i = 0; i <= length; i++)
        {
            double t = i / (double)length;
            int cx = ax + (int)Math.Round((bx - ax) * t + Math.Sin(t * Math.PI * 2)),
                cy = ay + (int)Math.Round((by - ay) * t - Math.Sin(t * Math.PI) * 2);
            int r = 1 + (int)Math.Round((radius - 1) * (1 - t));
            for (int x = cx - r; x <= cx + r; x++)
                for (int y = cy - r; y <= cy + r; y++)
                    if (!Main.tile[x, y].HasTile && (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r + 1)
                        Block(x, y, y > cy && Math.Abs(x - cx) < r ? TileOf<ForestRind>() : Bark);
        }
    }

    private static void Tether(int x, int y, int end)
    {
        for (; y < end; y++)
            Prop<ForestStay>(x, y + 1);
    }

    private static void WindChimney()
    {
        Clear(582, 598, 310, 433);
        Clear(599, 606, 310, 320);
        for (int y = 310; y < 433; y++)
            for (int x = 582; x <= 598; x++)
            {
                int shoulder = Math.Abs(x - Hollow);
                double twist = Math.Sin(x + y * .1);
                if (shoulder > 6 || shoulder > 4 && twist > .2)
                    Wall(x, y, WallOf<ForestOldGrowth>());
            }

        // The lower vines from the entrance meet the first four steps.
        for (int i = 0; i < 4; i++)
            Platform(i % 2 == 0 ? 582 : 588, i % 2 == 0 ? 592 : 598, 430 - 4 * i);
        for (int x = 582; x <= 598; x++)
            if (x != Hollow)
                Block(x, 406, TileOf<ForestTimber>());
        foreach (int y in new[] { 414, 382, 350, 320 })
            Platform(582, 598, y);
        for (int y = 315; y < 433; y++)
            if (!Main.tile[Hollow, y].HasTile)
                Prop<ShuttleLine>(Hollow, y + 1, y % 3);

        foreach (int edge in new[] { 582, 598 })
            Pillar(edge, 311, 433);
        foreach ((int floor, int side) in new[] { (414, 1), (382, -1), (350, 1) })
        {
            int wall = Hollow + side * 5;
            for (int i = 1; i <= 2; i++)
            {
                int y = floor - 10 * i;
                Platform(wall - 3, wall + 3, y);
                Prop<ForestBracket>(wall, y + 4, side > 0 ? 1 : 0);
                if (i == 1)
                    Prop<ForestWindow>(wall, y - 1, floor == 382 ? 0 : 1);
                else
                    Prop<ForestSpore>(wall, y, floor % 3);
                int anchor = wall - side * 3;
                Tether(anchor, y - 10, y - 4);
                Lantern(anchor, y - 4, i);
            }
            Prop<ForestBracket>(Hollow - side * 6, floor + 4, side < 0 ? 1 : 0);
            Prop<ForestBanner>(wall, floor, side > 0 ? 0 : 1);
        }
        Prop<BreezeVent>(594, 382);
        Prop<BreezeVent>(586, 350);
        Prop<ForestFern>(596, 320, 2);
        Platform(599, 615, 320);
        Pillar(600, 310, 320);
        Post(609, 320, 7, 1);
        Prop<ForestGable>(600, 310, 1);
        Prop<ForestBracket>(604, 324);
    }

    private static void FreightLine()
    {
        Platform(616, 662, 320);
        Bridge(617, 663, 320);
        // The broken shuttle landed in a real, open-sided freight car.
        for (int x = 625; x <= 650; x++)
            Block(x, 344, TileOf<ForestTimber>());
        Clear(631, 643, 345, 353);
        Prop<WindCar>(637, 353);
        Prop<ForestCupboard>(645, 344);
        Prop<ForestFern>(630, 344, 1);
        foreach (int x in new[] { 627, 649 })
        {
            Tether(x, 321, 344);
            Prop<ForestBracket>(x == 627 ? 629 : 647, 348, x == 627 ? 0 : 1);
        }
        for (int i = 1; i < 6; i++)
        {
            Step(615 + 2 * i, 320 + i * 4);
            Step(665 - 3 * i, 320 + i * 4);
            Tether(615 + 2 * i, 321, 320 + i * 4);
            Tether(665 - 3 * i, 321, 320 + i * 4);
        }
        for (int y = 317; y < 344; y++)
            Prop<ForestVine>(633, y + 1, y % 3);
        Pendant(639, 321, 5, 1);
        Pendant(644, 321, 3, 0);
        // The adjacent webs have a bough to hang from and clear swinging arcs.
        for (int x = 611; x <= 654; x++)
        {
            int edge = 305 - Math.Abs(x - 642) / 6;
            for (int y = edge - 1 - (654 - x) / 12; y <= edge; y++)
                Block(x, y, Bark);
        }
        Fork(602, 298, 619, 300, 5);
        Fork(616, 299, 629, 272, 4);
        Fork(620, 293, 649, 280, 3);
        Random leaf = new(77);
        Spray(629, 272, 15, true, leaf);
        Spray(649, 280, 12, true, leaf);
        Spray(619, 288, 9, true, leaf);
        Spray(638, 297, 12, false, leaf);
        Prop<ForestMantle>(621, 307);
        Prop<ForestMantle>(635, 310, 1);
        Prop<ForestTangle>(647, 312);
        Pendant(626, 304, 2, 0);
        Pendant(653, 306, 3, 2);
    }

    private static void WeaverHouse()
    {
        // The lower room is a kitchen. A taller, daylit loom under the roof
        // has three hanging targets immediately above the three moving drums.
        Platform(662, 706, 320);
        Platform(667, 707, 310);
        for (int x = 669; x <= 704; x++)
        {
            int inset = Math.Min(x - 669, 704 - x);
            int roof = 298 - inset / 2;
            for (int y = roof + 1; y < 320; y++)
            {
                bool planks = y < 299 || y >= 317 || y is 308 or 309 or 311;
                Wall(x, y, planks ? WallOf<ForestPlanks>() : WallOf<ForestPlaster>());
            }
            Block(x, 298, TileOf<ForestTimber>());
            Block(x, roof, TileOf<ForestTimber>());
            Block(x, roof - 1, TileOf<ForestThatch>());
        }
        foreach (int x in new[] { 670, 678, 698, 703 })
        {
            Pillar(x, 299, 310);
            Pillar(x, 311, 320);
        }
        Prop<WeaverLedger>(675, 310);
        Prop<ForestWindow>(674, 304);
        Prop<ForestWindow>(687, 317, 1);
        Prop<ForestShield>(682, 317);
        Prop<ForestBanner>(701, 317, 1);
        Prop<ForestFern>(701, 320, 2);
        Prop<ForestBanner>(701, 305);
        Prop<ForestCupboard>(701, 310);
        Prop<ForestHearth>(674, 320);
        Prop<ForestFeast>(687, 320);
        Prop<ForestLoom>(694, 320, 1);
        Prop<ForestCot>(682, 320, 1);
        Prop<WeaverTapestry>(666, 307);
        Prop<WeaverTapestry>(707, 306, 1);
        Prop<ForestGable>(686, 289);
        Prop<SwallowPennant>(693, 290);
        for (int i = 0; i < 3; i++)
            Prop<ThreadBanner>(681 + i * 7, 303, i);
        foreach (int x in new[] { 684, 692 })
            Pendant(x, 299, 2, 0);
        foreach (int x in new[] { 671, 701 })
            Prop<ForestBracket>(x, 324, x < 680 ? 0 : 1);
        for (int i = 0; i < 2; i++)
            Step(662 + 4 * i, 316 - 4 * i);
        for (int y = 307; y < 320; y++)
            Prop<ForestVine>(668, y + 1, y % 3);
        Platform(703, 705, 316);
        Platform(703, 705, 312);

        // A side stair curls out from the eaves to the stranded second shuttle.
        for (int i = 1; i <= 7; i++)
        {
            int x = 708 + (i <= 4 ? i : 8 - i) * 3;
            Step(x, 310 - i * 4);
            Tether(x, 281, 310 - i * 4);
        }
        Platform(699, 719, 280);
        Prop<CrownSail>(687, 281);
        Pillar(687, 281, 289);
        for (int x = 694; x <= 698; x++)
            Block(x, 280, TileOf<ForestTimber>());
        Prop<SwallowPennant>(719, 280);
        Post(701, 280, 6, 1);
        Prop<ForestBracket>(704, 284);
        Prop<ForestBracket>(717, 284, 1);
        Prop<WindCar>(684, 329);
        Pendant(677, 321, 6, 0);
        Pendant(695, 321, 3, 1);
        Fork(688, 354, 685, 330, 6);
        Fork(685, 339, 672, 323, 4);
        Fork(686, 337, 695, 324, 3);
        Spray(680, 344, 12, true, new Random(19));
    }

    private static void HighCrossing()
    {
        Platform(707, 767, 320);
        Bridge(706, 730, 320);
        Bridge(730, 760, 320);
        // A slack catch-line leads back up even before the cable is repaired.
        for (int x = 699; x <= 730; x++)
            Block(x, 340, TileOf<ForestTimber>());
        Clear(716, 720, 341, 350);
        Prop<WeaverTapestry>(718, 350, 1);
        Prop<ForestFern>(711, 340, 3);
        Tether(702, 321, 340);
        Tether(729, 321, 340);
        for (int i = 1; i < 5; i++)
        {
            Step(697 + i * 2, 320 + i * 4);
            Step(738 - i * 3, 320 + i * 4);
        }
        for (int y = 317; y < 340; y++)
            Prop<ForestVine>(708, y + 1, y % 3);
        for (int i = 1; i <= 3; i++)
            Step(730 + i * 2, 320 - i * 4);
        Lookout(735, 304, 10, 285);
        Prop<ForestFern>(741, 304, 1);
        Platform(754, 773, 320);
        Prop<BreezeVent>(765, 320);
        Prop<ForestBracket>(761, 324);
        Prop<SwallowPennant>(757, 315);
        for (int i = 1; i <= 4; i++)
            Step(756 - 2 * i, 320 - 4 * i);
    }

    private static void Mill()
    {
        // Three updrafts change direction across a fork in the crown.
        Platform(755, 772, 288);
        Platform(726, 751, 284);
        Step(753, 286);
        Prop<BreezeVent>(747, 284);
        Prop<ForestGable>(732, 284, 1);
        Prop<SwallowPennant>(759, 288);
        Prop<ForestBracket>(730, 288);
        Prop<ForestBracket>(746, 288, 1);
        Platform(738, 754, 260);
        Step(759, 263);
        Platform(764, 785, 264);
        Prop<BreezeVent>(777, 264);
        Post(766, 264, 7);
        Prop<SwallowPennant>(741, 260);
        Prop<WeaverTapestry>(751, 270);
        Prop<ForestBracket>(781, 268, 1);

        // A side wind carries a running jump across the last span. The
        // catch deck underneath returns to the fan instead of the forest floor.
        Platform(786, 798, 264);
        Platform(770, 783, 240);
        Prop<SwallowPennant>(774, 240);
        Prop<BreezeVent>(781, 240, 1);
        Prop<ForestBracket>(773, 244);
        Prop<ForestBracket>(782, 244, 1);
        MillHouse();

        // The three landings in open sky hang from different forks.
        Fork(695, 274, 720, 268, 3);
        Fork(721, 268, 741, 266, 3);
        Fork(722, 268, 716, 246, 4);
        Fork(726, 268, 728, 283, 4);
        Fork(810, 289, 809, 259, 10);
        Fork(806, 280, 788, 267, 6);
        Fork(790, 266, 776, 269, 4);
        Fork(805, 277, 825, 260, 5);
        Fork(823, 263, 846, 245, 4);
        Fork(826, 264, 847, 274, 4);
        Fork(793, 270, 773, 292, 5);
        Random leaves = new(281);
        Spray(715, 245, 17, true, leaves);
        Spray(729, 249, 11, true, leaves);
        Spray(802, 270, 11, true, leaves);
        Spray(847, 243, 12, true, leaves);
        Spray(853, 271, 11, true, leaves);
        // The descent passes between two layers of foliage. Keep a clear
        // vertical slot even where the high branches lean back over the route.
        for (int x = 830; x <= 838; x++)
            for (int y = 237; y < 298; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasTile)
                    continue;
                Wall(x, y, t.TileType == Bark || t.TileType == TileOf<ForestRind>() ?
                    WallOf<ForestOldGrowth>() : WallOf<ForestLeaves>());
                t.ClearTile();
            }
        Tether(741, 261, 266);
        Tether(754, 261, 284);
        Tether(766, 265, 288);
        Tether(771, 241, 264);
        Tether(783, 241, 264);
        Tether(714, 270, 280);
        Tether(705, 276, 280);
        Prop<ForestMantle>(817, 277);
        Prop<ForestTangle>(736, 274, 1);

        // A leeward descent with staggered perches. Missing the upper jump
        // lands on a fan or a branch, never back at the bottom of the tree.
        Platform(820, 841, 255);
        Platform(831, 843, 276);
        Platform(828, 839, 297);
        foreach ((int x, int y) in new[] { (836, 255), (840, 276), (830, 297) })
        {
            Post(x, y, 6, 1);
            Prop<ForestBracket>(x, y + 4, 1);
        }
        Prop<ForestFern>(826, 255, 1);
        Prop<SwallowPennant>(838, 297);
        Tether(821, 241, 255);
        Tether(839, 246, 255);
        Tether(834, 256, 276);
        Tether(842, 249, 276);
        Tether(838, 277, 297);
        Tether(831, 277, 297);
    }

    private static void MillHouse()
    {
        Platform(797, 822, 240);
        for (int x = 797; x <= 821; x++)
        {
            int dx = Math.Abs(x - 809);
            int roof = 220 - (12 - dx) / 2;
            Block(x, roof, TileOf<ForestTimber>());
            Block(x, roof - 1, TileOf<ForestGlaze>());
            for (int y = roof + 1; y < 263; y++)
                if (dx <= 8 || dx <= 10 && y < 224)
                    Wall(x, y, y < 221 || y >= 241 || dx >= 7 ? WallOf<ForestPlanks>() : WallOf<ForestMasonry>());
            Block(x, 220, TileOf<ForestTimber>());
            Block(x, 241, TileOf<ForestTimber>());
            if (dx <= 9)
                Block(x, 263, TileOf<ForestTimber>());
        }
        foreach (int side in new[] { -1, 1 })
        {
            int support = 809 + 8 * side;
            Pillar(support, 221, 240);
            Pillar(support, 242, 263);
            Prop<ForestBracket>(809 + side * 6, 245, side > 0 ? 1 : 0);
            Prop<ForestBanner>(809 + 11 * side, 227, 1);
            Prop<ForestWindow>(809 + 4 * side, 260, 1);
            Pendant(809 + side * 10, 242, 7, 1);
            Prop<ForestBracket>(809 + side * 11, 245, side > 0 ? 1 : 0);
        }
        Prop<ForestGable>(809, 213, 1);
        Prop<CrownSail>(809, 234);
        Pillar(809, 234, 235);
        Prop<WeaverTapestry>(809, 251);
        Prop<ForestFrieze>(809, 253, 1);
        Prop<SwallowPennant>(821, 240);
        Post(797, 240, 6, 1);
    }

    private static void SpringPassage()
    {
        Clear(774, 841, 310, 320);
        for (int x = 767; x <= 873; x++)
            if (!Main.tile[x, 320].HasTile)
                Block(x, 320, Deck);
        for (int x = 779; x <= 781; x++)
            for (int y = 310; y < 320; y++)
                Block(x, y, Bark);
        foreach (int x in new[] { 775, 787, 805, 819, 827 })
            Pendant(x, 310, x % 4 + 1, 1);
        foreach (int x in new[] { 793, 813 })
            Prop<ForestBanner>(x, 316, 1);
        Post(835, 320, 6, 1);
        Spring();
        for (int x = Altar - 5; x <= Altar + 5; x++)
            Block(x, 319, TileOf<ForestOpal>());
        Prop<SpringLock>(Altar, 319);
        Prop<SwallowPennant>(873, 320);
    }
}
