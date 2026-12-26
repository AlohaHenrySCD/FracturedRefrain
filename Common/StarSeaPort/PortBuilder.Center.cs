using System;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    private void CentralHill()
    {
        // Four entrances from the waterfront, four staggered climbs from
        // the tea walk and two pairs of forks into the lighthouse square.
        LandingStreet();
        MiddleTerraces();
        UpperGardens();
        Lookout(1531, -36, false);
        Lookout(1664, -36, true);
        Lighthouse(1560, 4, 11, 12);
        Lighthouse(1632, 3, 10, 14);
        StarGate();
        GardenWalks();
    }

    private void GardenWalks()
    {
        // Vines are rooted in the springers, never in the platform hatches.
        foreach (int x in new[] { 1500, 1683 })
            Decor<PortStarVineTile>(x, -5);
        foreach (int x in new[] { 1505, 1516, 1528, 1590, 1600, 1618, 1675, 1687 })
            Decor<PortStarVineTile>(x, -17);
        foreach (int x in new[] { 1519, 1530, 1548, 1562, 1576, 1613, 1623, 1644, 1662, 1675 })
            Decor<PortStarVineTile>(x, -29);
        foreach (int x in new[] { 1522, 1539, 1655, 1672 })
            Decor<PortStarVineTile>(x, -44);

        // Roof pitches change where the two covered walks meet the towers.
        Block<PortTimberBeamBlock>(1541, -45, 7);
        Wall<PortTimberWall>(1545, -44, 1, 8);
        Decor<PortBracketTile>(1546, -44, 1);
        Decor<PortHarborLantern>(1543, -44);
        for (int i = 0; i < 7; i++)
            Block<PortTealShingleBlock>(1541 + i, -46 - i / 2, 1, 1 + i / 2);
        Block<PortTimberBeamBlock>(1647, -45, 8);
        Wall<PortTimberWall>(1651, -44, 1, 8);
        Decor<PortBracketTile>(1647, -44);
        Decor<PortHarborLantern>(1652, -44);
        for (int i = 0; i < 8; i++)
            Block<PortTealShingleBlock>(1654 - i, -46 - i / 3, 1, 1 + i / 3);

        // A shaded tea balcony below the western lookout.
        Wall<PortTimberWall>(1507, -19, 9, 2);
        for (int x = 1507; x <= 1513; x += 3)
            Decor<PortAwningTile>(x, -19);
        Decor<PortBannerTile>(1523, -22);
        // Gilded cap over the council arch, echoed on the summit.
        Block<PortBronzeGiltBlock>(1574, -12, 7);
        Wall<PortBronzeDomeWall>(1575, -14, 5, 2);
    }

    private void StairCourt(int left, int floor, int dir)
    {
        int top = floor - 12;
        int start = dir > 0 ? left : left + 15;
        Block<PortCorniceTrimBlock>(left, top, 16);
        Flight(start + dir * 2, floor, dir, 12);
        Block<PortLimestoneBlock>(Math.Min(start, start + dir * 5), top + 1, 6);
        Block<PortCorniceTrimBlock>(Math.Min(start, start + dir), top + 2, 2);
        Wall<PortTimberWall>(start, top + 3, 1, 9);
        Decor<PortHarborLantern>(start + dir * 4, top + 2);
        // Arch return behind the upper steps. No foreground masonry in
        // the five rows used by pedestrians crossing underneath.
        for (int i = 8; i <= 13; i++)
        {
            int x = start + dir * i;
            Block<PortLimestoneBlock>(x, top + 14 - i, slope: dir > 0 ? SlopeDownRight : SlopeDownLeft);
            if (i > 8)
                Block<PortLimestoneBlock>(x, top + 15 - i);
        }
        int post = Math.Min(start + 14 * dir, start + 15 * dir);
        Block<PortLimestoneBlock>(post, top + 1, 2, 5);
        Block<PortCorniceTrimBlock>(post, top + 6, 2);
        Wall<PortTimberWall>(post, top + 7, 2, 5);
        if (floor != -12)
            Decor<PortStarVineTile>(post, top + 7);
    }

    private void LandingStreet()
    {
        StairCourt(1484, 0, 1);
        Arcade(1500, 1511, -12, 0, 1);
        Decor<PortMooringBollardTile>(1503, -2);
        Decor<PortBenchTile>(1506, -2);
        Decor<PortStreetLamp>(1510, -4);
        // Resident registry. Leave both door swings and the queue at the counter clear.
        Chamber(1512, 1545, -12, 0);
        Window(1516, -10, 5, 7);
        Window(1524, -9, 3, 5);
        Window(1534, -10, 7, 7);
        Wall<PortTimberWall>(1522, -11, 1, 11);
        Wall<PortTimberWall>(1532, -11, 1, 11);
        Decor<PortFlowerBoxTile>(1515, -2);
        Decor<PortNoticeBoardTile>(1518, -2);
        Decor<PortBookcaseTile>(1521, -4);
        Decor<PortCounterTile>(1525, -2, 1);
        Decor<PortHarborLantern>(1529, -11);
        Decor<PortBannerTile>(1532, -11);
        Decor<PortChairTile>(1534, -2, 1);
        Decor<PortTableTile>(1535, -2);
        Decor<PortBookcaseTile>(1539, -4);
        Decor<PortFlowerBoxTile>(1542, -2);
        StairCourt(1546, 0, 1);
        Block<PortCorniceTrimBlock>(1562, -12, 5);
        Decor<PortStreetLamp>(1564, -4);
        Decor<PortFlowerBoxTile>(1561, -2);

        // Council vestibule under the west arm of the triumphal arch.
        Chamber(1567, 1587, -12, 0);
        Window(1570, -10, 3, 6);
        Window(1582, -10, 3, 6);
        Wall<PortBronzeDomeWall>(1575, -11, 5, 10);
        Window(1576, -10, 3, 5);
        Decor<PortBannerTile>(1574, -11);
        Decor<PortBannerTile>(1580, -11);
        Decor<PortHarborLantern>(1577, -11);
        Decor<PortBookcaseTile>(1569, -4);
        Decor<PortNoticeBoardTile>(1572, -2);
        Decor<PortPortalDoorTile>(RegistryDoor.X, RegistryDoor.Y);
        Decor<PortChairTile>(1580, -2, 1);
        Decor<PortTableTile>(1581, -2);
        Decor<PortFlowerBoxTile>(1584, -2);
        Arcade(1588, 1610, -12, 0, 1);
        Decor<PortNoticeBoardTile>(1590, -2);
        Decor<PortBenchTile>(1599, -2);
        Decor<PortStreetLamp>(1603, -4);
        Decor<PortFlowerBoxTile>(1605, -2);
        StairCourt(1611, 0, -1);
        Block<PortCorniceTrimBlock>(1627, -12, 6);
        Decor<PortStreetLamp>(1629, -4);

        Chamber(1633, 1660, -12, 0);
        Window(1637, -9, 5, 7);
        Window(1652, -10, 4, 6);
        Wall<PortTimberWall>(1645, -11, 1, 11);
        Wall<PortTimberWall>(1651, -11, 1, 11);
        Decor<PortBookcaseTile>(1635, -4);
        Decor<PortShipWheelTile>(1639, -2);
        Decor<PortChairTile>(1641, -2, 1);
        Decor<PortDraftingTable>(1642, -3);
        Decor<PortPortalDoorTile>(OfficeDoor.X, OfficeDoor.Y);
        Decor<PortBannerTile>(1648, -11);
        Decor<PortHarborLantern>(1645, -11);
        Decor<PortHarborLantern>(1651, -11);
        Decor<PortNoticeBoardTile>(1652, -2);
        Decor<PortBookcaseTile>(1655, -4);

        // Fish market and the eastern approach face out to sea.
        Arcade(1661, 1684, -12, 0, 2);
        Decor<PortMarketStallTile>(1664, -3, 1);
        Decor<PortKegRackTile>(1669, -2);
        Decor<PortCrateTile>(1674, -2);
        Decor<PortMooringBollardTile>(1678, -2);
        Decor<PortStreetLamp>(1682, -4);
        StairCourt(1685, 0, -1);
    }

    private void MiddleTerraces()
    {
        Wall<PortBalustradeWall>(1484, -14, 217, 2);
        Decor<PortStreetLamp>(1499, -16);
        Decor<PortFlowerBoxTile>(1485, -14);
        Decor<PortBenchTile>(1501, -14);
        // Tea pavilion, open on the side of the hill.
        Arcade(1505, 1529, -24, -12, 2);
        Decor<PortCounterTile>(1508, -14);
        Dining(1511, -12);
        Dining(1520, -12);
        Decor<PortFlowerBoxTile>(1526, -14);
        StairCourt(1530, -12, 1);

        // The navigator reads from the long east-facing bay window.
        Chamber(1546, 1573, -24, -12);
        Window(1550, -22, 3, 5);
        Window(1557, -22, 6, 7);
        Window(1566, -21, 4, 6);
        Wall<PortTimberWall>(1555, -23, 1, 11);
        Wall<PortTimberWall>(1564, -23, 1, 11);
        Decor<PortBookcaseTile>(1549, -16);
        Decor<PortBookcaseTile>(1552, -16);
        Decor<PortChairTile>(1560, -14, 1);
        Decor<PortDraftingTable>(1561, -15);
        Decor<PortTelescopeTile>(1565, -15);
        Decor<PortFlowerBoxTile>(1569, -14);
        Decor<PortHarborLantern>(1559, -23);
        StairCourt(1574, -12, -1);
        Arcade(1590, 1601, -24, -12, 1);
        Decor<PortStreetLamp>(1593, -16);
        Decor<PortBenchTile>(1595, -14);
        Decor<PortFlowerBoxTile>(1598, -14);
        StairCourt(1602, -12, 1);

        // West-facing supper terrace, then the keeper's apartment.
        Arcade(1618, 1631, -24, -12, 1);
        Dining(1621, -12);
        Decor<PortFlowerBoxTile>(1627, -14);
        Chamber(1632, 1658, -24, -12);
        Window(1636, -21, 5, 6);
        Window(1648, -22, 6, 7);
        Decor<PortBedTile>(1635, -14);
        Decor<PortShadowArchTile>(1641, -16);
        Decor<PortHarborLantern>(1644, -23);
        Dining(1646, -12);
        Decor<PortBookcaseTile>(1651, -16);
        Decor<PortFlowerBoxTile>(1655, -14);
        StairCourt(1659, -12, -1);
        Arcade(1675, 1688, -24, -12, 1);
        Decor<PortBenchTile>(1679, -14);
        Decor<PortStreetLamp>(1693, -16);
        Decor<PortFlowerBoxTile>(1694, -14);
        Decor<PortBenchTile>(1696, -14);
    }

    private void UpperGardens()
    {
        Wall<PortBalustradeWall>(1505, -26, 184, 2);
        Decor<PortStreetLamp>(1506, -28);
        Decor<PortFlowerBoxTile>(1509, -26);
        Decor<PortBenchTile>(1514, -26);
        Arcade(1519, 1531, -36, -24, 1);
        Decor<PortBenchTile>(1524, -26);
        StairCourt(1532, -24, 1);
        Arcade(1548, 1577, -36, -24, 2);
        Decor<PortFlowerBoxTile>(1551, -26);
        Decor<PortCounterTile>(1555, -26, 1);
        Dining(1558, -24);
        Decor<PortBenchTile>(1569, -26);
        Decor<PortFlowerBoxTile>(1574, -26);
        StairCourt(1578, -24, 1);
        Block<PortCorniceTrimBlock>(1594, -36, 3);
        Decor<PortStreetLamp>(1595, -28);
        StairCourt(1597, -24, -1);
        Arcade(1613, 1645, -36, -24, 3);
        Decor<PortFlowerBoxTile>(1617, -26);
        Decor<PortBenchTile>(1619, -26);
        Decor<PortNoticeBoardTile>(1629, -26);
        Decor<PortTelescopeTile>(1638, -27);
        Decor<PortFlowerBoxTile>(1641, -26);
        StairCourt(1646, -24, -1);
        Arcade(1662, 1676, -36, -24, 1);
        Decor<PortFlowerBoxTile>(1666, -26);
        Decor<PortBenchTile>(1669, -26);
        Decor<PortStreetLamp>(1678, -28);
        Decor<PortFlowerBoxTile>(1684, -26);

        Wall<PortBalustradeWall>(1519, -38, 158, 2);
        Decor<PortStreetLamp>(1519, -40);
        Decor<PortFlowerBoxTile>(1521, -38);
        Decor<PortStreetLamp>(1546, -40);
        Decor<PortFlowerBoxTile>(1574, -38);
        Decor<PortStreetLamp>(1584, -40);
        Decor<PortStreetLamp>(1595, -40);
        Decor<PortStreetLamp>(1606, -40);
        Decor<PortFlowerBoxTile>(1614, -38);
        Decor<PortStreetLamp>(1653, -40);
        Decor<PortFlowerBoxTile>(1673, -38);
        Decor<PortStreetLamp>(1676, -40);
    }

    private void Lookout(int cx, int floor, bool east)
    {
        HipRoof(cx, floor - 9, 9, east ? 5 : 6);
        foreach (int side in new[] { -1, 1 })
        {
            Wall<PortTimberWall>(cx + 7 * side, floor - 8, 1, 8);
            Decor<PortBracketTile>(cx + (side < 0 ? -6 : 5), floor - 8, side < 0 ? 0 : 1);
            Decor<PortHarborLantern>(cx + 3 * side, floor - 8);
        }
        if (east)
            Decor<PortTelescopeTile>(cx, floor - 3);
        else
            Dining(cx - 2, floor);
        Decor<PortBannerTile>(cx - 1, floor - (east ? 17 : 18), 1);
    }

    private void Lighthouse(int cx, int count, int rise, int radius)
    {
        for (int level = 0; level < count; level++)
        {
            int floor = -36 - level * rise, deck = floor - rise;
            int width = radius - level, dir = level % 2 == 0 ? 1 : -1;
            Block<PortCorniceTrimBlock>(cx - width, deck, width * 2 + 1);
            Wall<PortPlasterWall>(cx - width + 1, deck + 1, width * 2 - 1, rise - 1);
            Wall<PortTimberWall>(cx - width + 1, floor - 2, width * 2 - 1, 2);
            foreach (int side in new[] { -1, 1 })
            {
                int edge = cx + side * width;
                Block<PortLimestoneBlock>(edge, deck + 1, 1, rise - 5);
                Block<PortCorniceTrimBlock>(edge, floor - 4);
                if (level == 0)
                    Decor<PortDoorClosed>(edge, floor - 3);
                else
                    Block<PortLimestoneBlock>(edge, floor - 3, 1, 3);
                Window(edge - 3 * side - 1, deck + 3, 3, rise - 5);
                Decor<PortHarborLantern>(edge - 2 * side, deck + 1);
            }
            if (level > 0)
                Window(cx - 1, deck + 2, 3, rise - 5);
            Flight(cx - dir * (rise / 2), floor, dir, rise, false);
            if (level == 0)
            {
                Decor<PortBookcaseTile>(cx - width + 2, floor - 4);
                if (count == 3)
                    Decor<PortPortalDoorTile>(SummitDoor.X, SummitDoor.Y);
                else
                    Decor<PortNoticeBoardTile>(cx + 6, floor - 2);
            }
            else if (level == count - 1)
                Decor<PortTelescopeTile>(cx - width + 1, floor - 3, 1);
            else if (level == 1)
                Decor<PortBedTile>(cx + width - 4, floor - 2, 1);
            else
                Decor<PortBookcaseTile>(cx - width + 1, floor - 4);
        }
        int gallery = -36 - rise * count;
        int r = radius - count;
        Block<PortTimberBeamBlock>(cx - r - 2, gallery, 2);
        Block<PortTimberBeamBlock>(cx + r + 1, gallery, 2);
        Wall<PortArchWindowWall>(cx - r + 2, gallery - 9, 2 * r - 3, 9);
        Wall<PortBalustradeWall>(cx - r - 2, gallery - 2, 2 * r + 5, 2);
        foreach (int side in new[] { -1, 1 })
        {
            int post = cx + (r - 1) * side;
            Block<PortBronzeGiltBlock>(post, gallery - 9, 1, 9);
            Decor<PortHarborLantern>(cx + 5 * side, gallery - 9);
            Decor<PortBannerTile>(cx + (r + 1) * side, gallery - 9);
        }
        Decor<PortStarBeaconTile>(cx - 3, gallery - 9);
        Cupola(cx, gallery - 11, r + 1, count == 4 ? 9 : 7);
    }

    private void StarGate()
    {
        const int cx = Plaza, cy = -68;
        for (int dx = -18; dx <= 18; dx++)
        for (int dy = -18; dy <= 18; dy++)
        {
            int d = dx * dx + dy * dy;
            if (d is >= 251 and <= 327)
                Block<PortBronzeGiltBlock>(cx + dx, cy + dy);
        }
        for (int i = 0; i < 8; i++)
        {
            int x = cx + (int)Math.Round(17 * Math.Cos(i * Math.PI / 4));
            int y = cy + (int)Math.Round(17 * Math.Sin(i * Math.PI / 4));
            Block<PortBronzeGiltBlock>(x - 1, y - 1, 3, 3);
            Block<PortCorniceTrimBlock>(x, y);
            if (i % 2 != 0)
                Decor<PortHarborLantern>(x, y + 2);
        }
        Block<PortBronzeGiltBlock>(cx, cy - 20, 1, 3);
        Decor<PortStreetLamp>(cx, cy - 24);
        Chain(cx, cy - 15, 11);
        Block<PortBronzeGiltBlock>(cx, cy - 4);
        Decor<PortStarBeaconTile>(cx - 3, cy - 3);

        Block<PortCorniceTrimBlock>(cx - 19, -50, 39);
        for (int dx = -17; dx <= 17; dx++)
        {
            int depth = 2 + (int)(6 * (1 - Math.Sqrt(1 - dx * dx / 289.0)));
            Block<PortLimestoneBlock>(cx + dx, -49, 1, depth);
            if (Math.Abs(dx) is 10 or 13 or 15 or 16)
                Block<PortLimestoneBlock>(cx + dx, -49 + depth, slope: dx < 0 ? SlopeUpLeft : SlopeUpRight);
        }
        foreach (int side in new[] { -1, 1 })
        {
            int x = cx + 18 * side;
            Block<PortBronzeGiltBlock>(x - 2, cy - 1, 5, 2);
            Block<PortBronzeGiltBlock>(x, cy, 1, 18);
            for (int j = 1; j <= 4; j++)
                Block<PortBronzeGiltBlock>(x - j * side, -50 - j, 1, 2);
            Block<PortLimestoneBlock>(x - 1, -49, 3, 7);
            Block<PortCorniceTrimBlock>(x - 1, -42, 3);
            Wall<PortTimberWall>(x - 1, -41, 3, 5);
            Decor<PortStarVineTile>(x - 1, -41);
            Decor<PortBannerTile>(x + 1, -41);
            Decor<PortHarborLantern>(cx + 7 * side, -47);
        }
        Block<PortBronzeGiltBlock>(cx - 1, -50, 3, 3);
        Decor<PortBannerTile>(cx, -47);
    }
}
