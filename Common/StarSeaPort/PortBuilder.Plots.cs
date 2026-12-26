using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    private void EastSlope()
    {
        // The bridge from the last stair court meets the tea gallery.
        Block<PortTimberBeamBlock>(1701, -12, 31, 2);
        Wall<PortBalustradeWall>(1701, -14, 31, 2);
        foreach (int x in new[] { 1704, 1711, 1726 })
        {
            Wall<PortTimberWall>(x, -10, 2, 10);
            Decor<PortBracketTile>(x - 2, -10, 1);
            Decor<PortBracketTile>(x + 2, -10);
        }
        Decor<PortHarborLantern>(1708, -10);
        Decor<PortHarborLantern>(1721, -10);
        Decor<PortStreetLamp>(1705, -4);
        Decor<PortFlowerBoxTile>(1707, -2);
        Chain(1723, -10, 3);
        Wall<PortTimberWall>(1712, -7, 12, 2);
        for (int x = 1712; x <= 1721; x += 3)
            Decor<PortAwningTile>(x, -7);
        Decor<PortCounterTile>(1713, -2);
        Dining(1718, 0);
        Decor<PortFlowerBoxTile>(1725, -2);
        Decor<PortBenchTile>(1729, -2);
        Chamber(1711, 1727, -23, -12);
        Window(1714, -21, 4, 6);
        Window(1721, -20, 4, 5);
        Decor<PortCounterTile>(1713, -14);
        Dining(1717, -12);
        Decor<PortFlowerBoxTile>(1723, -14);
        Decor<PortStreetLamp>(1702, -16);
        Decor<PortBenchTile>(1705, -14);
        Decor<PortFlowerBoxTile>(1729, -14);
        Decor<PortStarVineTile>(1715, -10);
        Decor<PortStarVineTile>(1730, -10);
        HipRoof(1719, -23, 10, 6);
        Decor<PortChimneyTile>(1721, -32);
        Decor<PortStarVineTile>(1709, -22);
        Decor<PortStarVineTile>(1728, -22);

        var plots = new StarSeaPortPrototypeBuilder(new Point(1736, Street - 27), plan);
        plots.BuildPlot(true, levelExit: true);
        plots.Decor<PortBenchTile>(67, 25);
        plots.Decor<PortFlowerBoxTile>(71, 25);
        plots.Decor<PortBenchTile>(77, 25);
        plots.Decor<PortBenchTile>(86, 25);
        plots.Decor<PortFlowerBoxTile>(89, 25);
        plots.Decor<PortMooringBollardTile>(107, 25);
        // Continue the submerged footing under the two open plots.
        Block<PortQuayStoneBlock>(1736, 4, 102, 4);
        foreach (int x in new[] { 1736, 1750, 1764, 1778, 1792, 1800, 1809, 1819, 1828, 1836 })
            Block<PortQuayStoneBlock>(x, 8, 2, 25);
        foreach (int x in new[] { 1838, 1846, 1854 })
            Block<PortTimberBeamBlock>(x, 4, 1, 10);
    }
}
