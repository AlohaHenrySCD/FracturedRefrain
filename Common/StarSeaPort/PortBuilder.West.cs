using System;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    private void WesternBasin()
    {
        Merchant();
        Block<PortStairPlatform>(1214, 0, 6);
        Wall<PortBalustradeWall>(1214, -2, 6, 2);
        Pier(1220, 1268);
        Decor<PortMooringBollardTile>(1220, -2);
        Decor<PortPlotSignTile>(1222, -2);
        Decor<PortStreetLamp>(1224, -4);
        // Unrailed west berth, 36 columns for an independent waterfront build.
        Decor<PortStreetLamp>(1261, -4);
        Decor<PortMooringBollardTile>(1262, -2);
        Decor<PortRopeCoilTile>(1265, -2);
        Flight(1268, 0, 1, 11);
        Chain(1217, 1, 10);
    }

    private void Merchant()
    {
        Block<PortTimberBeamBlock>(1148, 0, 66);
        for (int row = 1; row <= 12; row++)
        {
            int bow = 1148 + row + row * row / 14;
            int stern = 1213 - row * row / 16;
            Wall<PortTimberWall>(bow, row, stern - bow + 1, 1);
            Block<PortTimberBeamBlock>(bow, row, 3);
            Block<PortTimberBeamBlock>(stern - 2, row, 3);
            if (row is 1 or 6)
                Block<PortBronzeGiltBlock>(bow, row, stern - bow + 1);
            if (row is 11 or 12)
                Block<PortTimberBeamBlock>(bow, row, stern - bow + 1);
        }
        for (int x = 1160; x <= 1206; x += 6)
            Wall<PortArchWindowWall>(x, 3, 2, 2);
        for (int i = 0; i < 10; i++)
            Block<PortTimberBeamBlock>(1140 + i, -9 + i / 2, 1, 2);
        Block<PortBronzeGiltBlock>(1140, -9, 2);
        Wall<PortTimberWall>(1148, -4, 2, 4);
        Wall<PortBalustradeWall>(1149, -2, 41, 2);
        Decor<PortStreetLamp>(1151, -4);
        Decor<PortBenchTile>(1153, -2);
        Decor<PortRopeCoilTile>(1159, -2);
        Decor<PortKegRackTile>(1162, -2);
        Decor<PortCrateTile>(1164, -2);
        Decor<PortShipWheelTile>(1171, -2);
        Decor<PortMooringBollardTile>(1175, -2);
        Decor<PortRopeCoilTile>(1185, -2);

        Chamber(1190, 1212, -9, 0);
        Window(1193, -7, 5, 5);
        Window(1203, -7, 6, 5);
        Decor<PortBedTile>(1192, -2);
        Dining(1199, 0);
        Decor<PortKegRackTile>(1208, -2);
        Block<PortTimberBeamBlock>(1187, -9, 3);
        Flight(1178, 0, 1, 9, false);
        Wall<PortBalustradeWall>(1187, -11, 7, 2);
        Block<PortBronzeGiltBlock>(1187, -9, 6);
        Decor<PortShipWheelTile>(1188, -11);
        Chamber(1194, 1210, -18, -9);
        Window(1197, -16, 3, 4);
        Window(1203, -16, 5, 5);
        Decor<PortBookcaseTile>(1196, -13);
        Decor<PortDraftingTable>(1201, -12);
        Decor<PortChairTile>(1200, -11, 1);
        Decor<PortBedTile>(1205, -11, 1);
        HipRoof(1202, -18, 10, 4);
        Decor<PortBannerTile>(1207, -25, 1);

        // Separately bellied courses on the mainmast. The aft sail
        // clears both the raised cabin and the walkable wheel deck.
        Mast(1172, -61, -8);
        Wall<PortTimberWall>(1172, -8, 2, 8);
        Mast(1202, -48, -22);
        Sail(1171, -53, 17, 17, -1);
        Sail(1171, -35, 21, 23, -1);
        Sail(1174, -52, 17, 12, 1);
        Sail(1174, -34, 19, 14, 1);
        Sail(1201, -41, 17, 12, -1);
        Sail(1204, -40, 15, 10, 1);
        Chain(1169, -10, 10);
        Chain(1153, -14, 12);
        Chain(1185, -15, 6);
        Chain(1209, -25, 5);
        Block<PortTimberBeamBlock>(1168, -11, 9);
        Decor<PortHarborLantern>(1168, -10);
        Decor<PortHarborLantern>(1176, -10);
    }

    private void Mast(int x, int top, int heel)
    {
        Block<PortTimberBeamBlock>(x, top, 2, heel - top);
        Block<PortBronzeGiltBlock>(x, top, 2);
        Block<PortTimberBeamBlock>(x - 3, top + 4, 8);
        Wall<PortBalustradeWall>(x - 3, top + 2, 8, 2);
        Decor<PortBannerTile>(x, top - 3, 1);
        Decor<PortHarborLantern>(x - 3, top + 5);
        Decor<PortHarborLantern>(x + 4, top + 5);
    }

    private void Sail(int mast, int top, int height, int width, int dir)
    {
        for (int i = 0; i < height; i++)
        {
            double t = i / (double)(height - 1);
            int span = (int)Math.Round(width * (.24 + .6 * t + .29 * Math.Sin(t * Math.PI)));
            int edge = mast + dir * (span - 1);
            int left = Math.Min(edge, mast);
            Wall<PortSailWall>(left, top + i, span, 1);
            if (i == 0 || i == height - 1 || i == height / 2)
            {
                Block<PortTimberBeamBlock>(left, top + i, span);
                Block<PortBronzeGiltBlock>(edge, top + i);
            }
        }
    }

    private void MarketStreet()
    {
        Arcade(1279, 1315, -11, 0, 3);
        foreach (int x in new[] { 1273, 1283, 1293, 1304, 1310 })
        {
            Decor<PortMarketStallTile>(x, -3, x / 10 % 2);
            if (x != 1310)
                Decor<PortFlowerBoxTile>(x + 4, -2);
        }
        Decor<PortStreetLamp>(1281, -4);
        Decor<PortKegRackTile>(1289, -2);
        Decor<PortStarVineTile>(1290, -5);
        Decor<PortBannerTile>(1279, -5);
        Decor<PortBannerTile>(1314, -5);
        Decor<PortStarVineTile>(1316, -16);
        Decor<PortStarVineTile>(1341, -16);
        Decor<PortStarVineTile>(1358, -16);
        Decor<PortMooringBollardTile>(1299, -2);
        Decor<PortStreetLamp>(1301, -4);

        // The herb merchant's drying loft opens onto the garden stair.
        Wall<PortBalustradeWall>(1279, -13, 37, 2);
        Wall<PortTimberWall>(1282, -7, 6, 2);
        Wall<PortTimberWall>(1293, -6, 6, 2);
        Wall<PortTimberWall>(1305, -7, 9, 2);
        foreach (int x in new[] { 1282, 1285, 1305, 1308 })
            Decor<PortAwningTile>(x, -7);
        Decor<PortAwningTile>(1293, -6);
        Decor<PortAwningTile>(1296, -6);
        Wall<PortTimberWall>(1282, -5, 1, 5);
        Wall<PortTimberWall>(1313, -5, 1, 5);
        Chamber(1283, 1299, -20, -11);
        Window(1286, -18, 4, 5);
        Window(1293, -17, 3, 4);
        Decor<PortFlowerBoxTile>(1285, -13);
        Decor<PortFlowerBoxTile>(1287, -13);
        Decor<PortCounterTile>(1291, -13);
        Decor<PortChairTile>(1294, -13);
        Decor<PortStarVineTile>(1290, -19);
        HipRoof(1291, -20, 10, 5);
        Decor<PortBannerTile>(1290, -28, 1);
        Decor<PortFlowerBoxTile>(1280, -13);
        Decor<PortBenchTile>(1311, -13);
        Flight(1301, -11, 1, 11);
        Block<PortCorniceTrimBlock>(1312, -22, 5);
        Wall<PortTimberWall>(1314, -21, 2, 10);
        Decor<PortStreetLamp>(1313, -26);

        // Bakery below the observatory, with a tall flue rising through
        // the western terrace. The stove and its cap share a masonry axis.
        Chamber(1316, 1342, -11, 0);
        Window(1319, -8, 4, 5);
        Window(1327, -9, 4, 6);
        Window(1336, -8, 3, 5);
        Decor<PortOvenTile>(1318, -3);
        Wall<PortTimberWall>(1318, -10, 1, 7);
        Decor<PortCounterTile>(1322, -2);
        Decor<PortCounterTile>(1325, -2);
        Dining(1330, 0);
        Decor<PortFlowerBoxTile>(1338, -2);
        Decor<PortAwningTile>(1322, -6);
        Decor<PortAwningTile>(1325, -6);
        Decor<PortHarborLantern>(1329, -10);
        Arcade(1316, 1342, -22, -11, 2);
        Block<PortQuayStoneBlock>(1318, -25, 2, 3);
        Decor<PortChimneyTile>(1318, -28);
        Decor<PortCounterTile>(1321, -13);
        Dining(1325, -11);
        Decor<PortBenchTile>(1334, -13);
        Decor<PortFlowerBoxTile>(1338, -13);

        // A second public ascent, sheltered by the observatory's east nave.
        Block<PortTimberBeamBlock>(1343, -11, 17);
        Flight(1345, 0, 1, 11);
        Wall<PortTimberWall>(1358, -10, 2, 10);
        Decor<PortMooringBollardTile>(1357, -2);
        Decor<PortHarborLantern>(1346, -10);
        Arcade(1343, 1359, -22, -11, 1);
        Decor<PortFlowerBoxTile>(1346, -13);
        Decor<PortBenchTile>(1348, -13);
        Decor<PortStreetLamp>(1356, -15);
        Observatory();

        Chamber(1360, 1390, -11, 0);
        Window(1363, -8, 4, 5);
        Window(1373, -9, 4, 6);
        Window(1384, -8, 4, 5);
        Decor<PortLumberRackTile>(1362, -2);
        Decor<PortLumberRackTile>(1365, -2);
        Decor<PortShadowArchTile>(1370, -4);
        Decor<PortChairTile>(1375, -2, 1);
        Decor<PortDraftingTable>(1376, -3);
        Decor<PortCrateTile>(1383, -2);
        Decor<PortCrateTile>(1385, -2);
        Decor<PortHarborLantern>(1377, -10);
        Block<PortCorniceTrimBlock>(1360, -22, 31);
        Flight(1373, -11, -1, 11);
        Wall<PortBalustradeWall>(1360, -13, 15, 2);
        Chamber(1375, 1390, -22, -11);
        Window(1378, -20, 4, 6);
        Decor<PortBookcaseTile>(1385, -15);
        Decor<PortBedTile>(1377, -13);
        Decor<PortChairTile>(1383, -13);
        Wall<PortBalustradeWall>(1353, -24, 38, 2);
        Decor<PortStreetLamp>(1356, -26);
        Decor<PortFlowerBoxTile>(1358, -24);
        Decor<PortBenchTile>(1368, -24);
        Decor<PortFlowerBoxTile>(1371, -24);
        // A glazed sawtooth roof over the stone cutter's pattern library.
        for (int x = 1374; x <= 1392; x++)
        {
            int y = -25 - (x - 1374) / 3;
            Block<PortTealShingleBlock>(x, y, 1, 2);
            Wall<PortTealRoofWall>(x, y + 2, 1, -24 - y);
        }
        Block<PortTimberBeamBlock>(1390, -28, 1, 6);
        Block<PortTimberBeamBlock>(1376, -23, 1, 1);
        Window(1382, -26, 5, 4);
        Decor<PortBannerTile>(1391, -33, 1);
        // Timber footbridge over the small square links the masons' stair
        // to the chandler's terrace, two steps down from the west gallery.
        Block<PortTimberBeamBlock>(1391, -11, 6);
        Block<PortStairPlatform>(1397, -11, slope: SlopeDownLeft);
        Block<PortStairPlatform>(1398, -10, slope: SlopeDownLeft);
        Block<PortTimberBeamBlock>(1399, -9, 4);
        Wall<PortBalustradeWall>(1391, -13, 6, 2);
        Block<PortStairPlatform>(1403, -9, 5);
        Wall<PortBalustradeWall>(1399, -11, 4, 2);
        Wall<PortTimberWall>(1395, -10, 1, 10);
        Wall<PortTimberWall>(1399, -8, 1, 8);
        Decor<PortBracketTile>(1391, -10);
        Decor<PortStarVineTile>(1394, -10);
        Decor<PortHarborLantern>(1399, -8);
        Decor<PortFlowerBoxTile>(1393, -13);
        Wall<PortBalustradeWall>(1391, -2, 9, 2);
        Decor<PortBenchTile>(1392, -2);
        Decor<PortNoticeBoardTile>(1396, -2);
    }

    private void Observatory()
    {
        const int cx = 1336;
        Chamber(1322, 1350, -34, -22);
        for (int x = 1325; x <= 1345; x += 5)
        {
            Window(x, -32, 3, 7);
            Wall<PortTimberWall>(x + 3, -33, 1, 11);
        }
        Decor<PortBookcaseTile>(1324, -26);
        Decor<PortTelescopeTile>(1330, -25, 1);
        Decor<PortChairTile>(1334, -24, 1);
        Decor<PortDraftingTable>(1335, -25);
        Decor<PortTelescopeTile>(1342, -25);
        Decor<PortBookcaseTile>(1346, -26);
        Decor<PortHarborLantern>(cx, -33);
        Cupola(cx, -35, 15, 11, false);
        Decor<PortStarVineTile>(1320, -33);
        Decor<PortStarVineTile>(1351, -33);
    }

    private void TwinHouses()
    {
        BuildShop();
        BuildResidence();
        BuildRoof();
        BuildArcade();
        BuildTower(tavern: true);
        // The chandler's dwelling retains the original per-client facade.
        Decor<PortBedTile>(38, 16, 1);
        Decor<PortBookcaseTile>(25, 14);
        Decor<PortRopeCoilTile>(37, 25);
        Decor<PortFlowerBoxTile>(53, 16);
        Decor<PortCounterTile>(65, 25, 1);
        Decor<PortKegRackTile>(73, 25);
        Decor<PortNoticeBoardTile>(63, 16);
        Decor<PortTelescopeTile>(74, 6);
        Decor<PortChimneyTile>(71, -8);
        Decor<PortBenchTile>(84, 25);
        Decor<PortMooringBollardTile>(87, 25);
    }
}
