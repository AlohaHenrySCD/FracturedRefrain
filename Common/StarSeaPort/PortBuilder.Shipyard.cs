using System;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    private void Shipyard()
    {
        Crane();
        SailLoft();
        DryDock();
        Pier(2028, 2050, channel: true);
        Wall<PortBalustradeWall>(2028, -2, 23, 2);
        Decor<PortMooringBollardTile>(2028, -2);
        Decor<PortRopeCoilTile>(2031, -2);
        Decor<PortBenchTile>(2034, -2);
        Decor<PortStreetLamp>(2037, -4);
        Decor<PortMooringBollardTile>(2049, -2);
        Block<PortTimberBeamBlock>(2039, -8, 10);
        Wall<PortTimberWall>(2040, -7, 1, 7);
        Wall<PortTimberWall>(2047, -7, 1, 7);
        Wall<PortArchWindowWall>(2041, -14, 5, 6);
        Block<PortLimestoneBlock>(2040, -14, 1, 6);
        Block<PortLimestoneBlock>(2046, -14, 1, 6);
        Decor<PortHarborLantern>(2043, -14);
        Decor<PortHarborLantern>(2040, -7);
        Block<PortStairPlatform>(2039, -8);
        Chain(2039, -7, 7);
        Decor<PortHarborLantern>(2047, -7);
        Cupola(2043, -16, 5, 4);
    }

    private void Wheel(int cx, int cy, int radius)
    {
        for (int x = -radius; x <= radius; x++)
        for (int y = -radius; y <= radius; y++)
        {
            int d = x * x + y * y;
            if (Math.Abs(d - radius * radius) <= radius || d < 3)
                Block<PortBronzeGiltBlock>(cx + x, cy + y);
            else if (d < radius * radius && (x == 0 || y == 0 || Math.Abs(x) == Math.Abs(y)))
                Block<PortTimberBeamBlock>(cx + x, cy + y);
        }
        Block<PortCorniceTrimBlock>(cx, cy);
    }

    private void Crane()
    {
        foreach (int x in new[] { 1870, 1879 })
        {
            Wall<PortTimberWall>(x, -6, 2, 6);
            Block<PortTimberBeamBlock>(x, -44, 2, 38);
            foreach (int y in new[] { -44, -36, -27, -9 })
                Block<PortBronzeGiltBlock>(x - 1, y, 4);
        }
        for (int i = 0; i <= 8; i++)
        {
            Block<PortTimberBeamBlock>(1871 + i, -35 + i, 1, 2);
            Block<PortTimberBeamBlock>(1871 + i, -27 - i, 1, 2);
        }
        Block<PortTimberBeamBlock>(1873, -44, 5);
        Wall<PortBalustradeWall>(1869, -46, 13, 2);
        Decor<PortBannerTile>(1870, -47, 1);
        Decor<PortStreetLamp>(1880, -48);
        Block<PortTimberBeamBlock>(1865, -9, 21, 2);
        Wall<PortBalustradeWall>(1865, -11, 21, 2);
        Decor<PortHarborLantern>(1867, -7);
        Decor<PortHarborLantern>(1884, -7);
        Decor<PortBracketTile>(1868, -7, 1);
        Decor<PortBracketTile>(1881, -7);
        // Twin chord jib and diagonal compression strut under the long arm.
        for (int x = 1859; x <= 1902; x++)
        {
            int y = -35 - (x - 1859) / 3;
            Block<PortTimberBeamBlock>(x, y, 1, 2);
            if (x % 6 == 0)
                Block<PortBronzeGiltBlock>(x, y, 1, 2);
            if (x >= 1880)
            {
                int strut = -24 - (x - 1880);
                Block<PortTimberBeamBlock>(x, strut, 1, 2);
                if (x % 6 == 0)
                    Block<PortBronzeGiltBlock>(x, y + 2, 1, strut - y - 2);
            }
        }
        Wheel(1875, -18, 8);
        Wheel(1859, -35, 2);
        Wheel(1902, -49, 3);
        Chain(1859, -32, 14);
        Block<PortBronzeGiltBlock>(1856, -18, 7, 4);
        Block<PortQuayStoneBlock>(1857, -17, 5, 2);
        Chain(1902, -45, 27);
        Wheel(1902, -17, 2);
        for (int i = 1; i <= 4; i++)
        {
            Block<PortTimberBeamBlock>(1901 - i, -16 + i);
            Block<PortTimberBeamBlock>(1903 + i, -16 + i);
        }
        Chain(1897, -11, 4);
        Chain(1907, -11, 4);
        Block<PortTimberBeamBlock>(1896, -7, 13);
        Block<PortBronzeGiltBlock>(1896, -6, 13);
        Decor<PortCrateTile>(1898, -9);
        Decor<PortCrateTile>(1900, -9);
        Decor<PortRopeCoilTile>(1902, -9);
        Decor<PortCrateTile>(1904, -9);
        Decor<PortStreetLamp>(1856, -4);
        Decor<PortRopeCoilTile>(1860, -2);
        Decor<PortLumberRackTile>(1864, -2);
        Decor<PortCrateTile>(1871, -2);
        Decor<PortCrateTile>(1873, -2);
        Decor<PortKegRackTile>(1878, -2);
        Decor<PortNoticeBoardTile>(1883, -2);
        Decor<PortMooringBollardTile>(1890, -2);
        Decor<PortStreetLamp>(1895, -4);
        Decor<PortBenchTile>(1901, -2);
    }

    private void SailLoft()
    {
        Flight(1909, 0, 1, 11);
        Chamber(1920, 1951, -11, 0);
        Window(1924, -9, 6, 6);
        Window(1940, -9, 7, 6);
        Wall<PortTimberWall>(1931, -10, 1, 10);
        Wall<PortTimberWall>(1937, -10, 1, 10);
        Decor<PortLumberRackTile>(1922, -2);
        Decor<PortChairTile>(1925, -2, 1);
        Decor<PortDraftingTable>(1926, -3);
        Decor<PortRopeCoilTile>(1930, -2);
        Decor<PortPortalDoorTile>(YardDoor.X, YardDoor.Y);
        Decor<PortShipWheelTile>(1938, -2);
        Decor<PortLumberRackTile>(1941, -2);
        Decor<PortCrateTile>(1946, -2);
        Decor<PortCrateTile>(1948, -2);
        Decor<PortBannerTile>(1934, -10);
        Decor<PortHarborLantern>(1931, -10);
        Decor<PortHarborLantern>(1937, -10);
        Decor<PortNoticeBoardTile>(1915, -2);
        Wall<PortBalustradeWall>(1920, -13, 32, 2);
        Decor<PortFlowerBoxTile>(1921, -13);
        Decor<PortStreetLamp>(1924, -15);
        Chamber(1927, 1947, -22, -11);
        Window(1930, -20, 5, 6);
        Window(1940, -19, 4, 5);
        Wall<PortSailWall>(1936, -21, 3, 7);
        Decor<PortBedTile>(1929, -13);
        Decor<PortBookcaseTile>(1933, -15);
        Decor<PortChairTile>(1938, -13, 1);
        Decor<PortDraftingTable>(1939, -14);
        Decor<PortRopeCoilTile>(1944, -13);
        Decor<PortLumberRackTile>(1949, -13);
        HipRoof(1937, -22, 12, 7);
        Decor<PortChimneyTile>(1940, -32);
        Decor<PortBannerTile>(1935, -32, 1);
        Decor<PortStarVineTile>(1925, -21);
        Decor<PortStarVineTile>(1948, -21);
    }

    private void DryDock()
    {
        const int center = 1990, radius = 37;
        for (int dx = -radius; dx <= radius; dx++)
        {
            int x = center + dx;
            int arch = (int)Math.Round(24 * Math.Sqrt(1 - dx * dx / (double)(radius * radius)));
            int y = -32 - arch;
            if (Math.Abs(dx) == radius)
                Block<PortTealShingleBlock>(x, y - 6, 1, 3);
            Block<PortTealShingleBlock>(x, y - 3, 1, 3);
            Block<PortTimberBeamBlock>(x, y, 1, 2);
            if (arch > 1)
                Wall<PortTealRoofWall>(x, y + 2, 1, arch - 1);
            if (arch >= 12)
                Wall<PortArchWindowWall>(x, -42, 1, 6);
            if (dx % 7 == 0)
                Block<PortTimberBeamBlock>(x, y + 1, 1, arch);
            if (arch >= 4)
            {
                int rib = -32 - (arch - 4) / 2;
                Block<PortTimberBeamBlock>(x, rib, 1, 2);
                if (dx % 7 == 0)
                    Block<PortBronzeGiltBlock>(x, rib);
            }
        }
        // A maintenance walk under the clerestory. The second rib curves
        // down into the side piers, leaving the center high for the lights.
        Block<PortTimberBeamBlock>(1953, -32, 75, 2);
        Wall<PortBalustradeWall>(1955, -34, 71, 2);
        for (int x = 1962; x <= 2018; x++)
            for (int y = -36; y < -32; y++)
                ClearBlock(x, y);
        Decor<PortStreetLamp>(1970, -36);
        Decor<PortStreetLamp>(2010, -36);
        Decor<PortRopeCoilTile>(1974, -34);
        Decor<PortLumberRackTile>(2006, -34);
        for (int i = 0; i < 15; i++)
        {
            int h = i * i / 19;
            foreach (int dir in new[] { -1, 1 })
                Block<PortTimberBeamBlock>(center + (20 + i) * dir, -30 + h, 1, 2);
        }
        foreach (int x in new[] { 1953, 2025 })
        {
            Block<PortLimestoneBlock>(x, -30, 3, 24);
            Block<PortTimberBeamBlock>(x + 1, -30, 1, 23);
            Block<PortCorniceTrimBlock>(x, -6, 3);
            Wall<PortTimberWall>(x, -5, 3, 5);
            Decor<PortBannerTile>(x + 1, -5);
        }
        foreach (int x in new[] { 1978, 1990, 2002 })
        {
            int drop = x == center ? 3 : 5;
            Chain(x, -30, drop);
            Block<PortBronzeGiltBlock>(x - 1, -30 + drop, 3);
            if (x == center)
                Decor<PortStarBeaconTile>(x - 3, -29 + drop);
            else
                Decor<PortHarborLantern>(x, -29 + drop);
        }
        Slipway();
        Keel();
        Scaffold();
    }

    private void Slipway()
    {
        // The platform street crosses a lower slip. The eastern trestles
        // are background posts down to the water, all the way out to sea.
        Block<PortStairPlatform>(1953, 0, 75);
        Block<PortQuayStoneBlock>(1953, 6, 48, 4);
        Block<PortTimberBeamBlock>(1959, 5, 42);
        Block<PortStairPlatform>(1953, 1);
        for (int i = 0; i < 5; i++)
            Block<PortStairPlatform>(1954 + i, i + 1, slope: SlopeDownLeft);
        Block<PortStairPlatform>(2001, 5, 6);
        Block<PortStairPlatform>(2007, 6, 21);
        for (int x = 1964; x <= 1998; x += 8)
        {
            Block<PortTimberBeamBlock>(x, 0, 2);
            Decor<PortHarborLantern>(x, 1);
        }
        foreach (int x in new[] { 1956, 1966, 1974, 1984, 1994, 2004, 2017, 2023 })
            Wall<PortTimberWall>(x, 1, 1, 4);
    }

    private void Keel()
    {
        for (int row = 0; row < 10; row++)
        {
            int l = 1967 + row * row / 10;
            int r = 2014 - row - row * row / 11;
            Wall<PortTimberWall>(l, -15 + row, r - l + 1, 1);
            Block<PortTimberBeamBlock>(l, -15 + row, 2);
            Block<PortTimberBeamBlock>(r - 1, -15 + row, 2);
            if (row is 0 or 9)
                Block<PortTimberBeamBlock>(l, -15 + row, r - l + 1);
            if (row == 2)
                Block<PortBronzeGiltBlock>(l, -15 + row, r - l + 1);
        }
        for (int x = 1975; x <= 2005; x += 6)
        {
            Block<PortTimberBeamBlock>(x, -14, 1, x > 1999 ? 5 : 8);
            Block<PortBronzeGiltBlock>(x, -14);
        }
        for (int x = 1976; x <= 1996; x += 10)
        {
            Wall<PortTimberWall>(x, -5, 2, 5);
            if (x < 1996)
                Decor<PortBracketTile>(x + 2, -5);
            if (x > 1976)
                Decor<PortBracketTile>(x - 2, -5, 1);
        }
        Wall<PortBalustradeWall>(1968, -17, 19, 2);
        Decor<PortShipWheelTile>(1970, -17);
        Decor<PortRopeCoilTile>(1975, -17);
        Decor<PortLumberRackTile>(1980, -17);
        Decor<PortDraftingTable>(1993, -18);
        Decor<PortStreetLamp>(2001, -19);
        Decor<PortRopeCoilTile>(2006, -17);
        for (int i = 0; i < 4; i++)
            Block<PortTimberBeamBlock>(2011 + i, -16 - i, 1, 2);
    }

    private void Scaffold()
    {
        foreach (int x in new[] { 1957, 1965, 2016, 2023 })
            Wall<PortTimberWall>(x, -18, 1, 18);
        Block<PortStairPlatform>(1956, -7, 12);
        Block<PortStairPlatform>(1956, -15, 11);
        Flight(1958, 0, 1, 7, false);
        Flight(1964, -7, -1, 8, false);
        Block<PortStairPlatform>(2015, -15, 10);
        Block<PortStairPlatform>(2013, -7, 12);
        Flight(2022, 0, -1, 7, false);
        Flight(2016, -7, 1, 8, false);
        Block<PortTimberBeamBlock>(1962, -15, 5);
        Block<PortTimberBeamBlock>(2015, -15, 4);
        Decor<PortLumberRackTile>(1962, -17);
        Decor<PortRopeCoilTile>(2016, -17);
        Block<PortTimberBeamBlock>(1968, 0, 5);
        Block<PortTimberBeamBlock>(1983, 0, 5);
        Block<PortTimberBeamBlock>(2006, 0, 6);
        Decor<PortDraftingTable>(1968, -3);
        Decor<PortRopeCoilTile>(1983, -2);
        Decor<PortLumberRackTile>(2007, -2);
        Decor<PortStreetLamp>(2011, -4);
        // Chain ladder to the top walk, threaded through a clear bay.
        Block<PortStairPlatform>(1962, -32, 5);
        for (int x = 1962; x <= 1966; x++)
            ClearBlock(x, -31);
        Chain(1965, -31, 16);
        Block<PortStairPlatform>(1962, -23, 7);
        Block<PortTimberBeamBlock>(1966, -23, 3);
        Decor<PortRopeCoilTile>(1966, -25);
        Decor<PortHarborLantern>(1968, -22);
        Chain(1962, -31, 8);
        Chain(1968, -28, 5);
    }
}
