using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    private void HallShell()
    {
        Block<PortQuayStoneBlock>(0, 0, 56, 2);
        Block<PortQuayStoneBlock>(0, 24, 56, 2);
        Block<PortQuayStoneBlock>(0, 2, 2, 22);
        Block<PortQuayStoneBlock>(54, 2, 2, 22);
        Wall<PortPlasterWall>(2, 2, 52, 22);
        Wall<PortTimberWall>(2, 22, 52, 2);
        Block<PortTimberBeamBlock>(2, 2, 52);
        Decor<PortPortalDoorTile>(HallDoor.X, HallDoor.Y);
    }

    private void TravellersInn()
    {
        HallShell();
        // Split galleries above the bar and the feast table, with the two
        // rooms opening onto a common landing overlooking the hearth.
        Chamber(2, 20, 2, 12, sealedEnd: 2);
        Chamber(35, 53, 2, 12, sealedEnd: 53);
        Block<PortTimberBeamBlock>(2, 12, 52);
        Window(5, 4, 5, 6);
        Window(14, 5, 3, 5);
        Window(39, 4, 7, 6);
        Decor<PortBedTile>(4, 10);
        Decor<PortFlowerBoxTile>(8, 10);
        Dining(10, 12);
        Decor<PortBookcaseTile>(16, 8);
        Decor<PortBookcaseTile>(37, 8);
        Decor<PortChairTile>(41, 10, 1);
        Decor<PortTableTile>(42, 10);
        Decor<PortFlowerBoxTile>(45, 10);
        Decor<PortBedTile>(48, 10, 1);
        Window(23, 4, 9, 6);
        Wall<PortBalustradeWall>(21, 10, 14, 2);
        Decor<PortHarborLantern>(27, 3);
        Decor<PortStarVineTile>(22, 3);
        Decor<PortStarVineTile>(31, 3);
        Flight(18, 24, 1, 12, false);
        foreach (int x in new[] { 2, 15, 31, 43, 52 })
        {
            Wall<PortTimberWall>(x, 13, 2, 11);
            Block<PortTimberBeamBlock>(x, 13, 2, 3);
            if (x > 2 && x != 31)
                Decor<PortBracketTile>(x - 2, 13, 1);
            if (x < 52)
                Decor<PortBracketTile>(x + 2, 13);
        }
        Window(6, 15, 7, 6);
        Window(34, 15, 8, 6);
        Window(46, 15, 4, 5);
        foreach (int x in new[] { 7, 12, 35, 40, 48 })
            Decor<PortHarborLantern>(x, 13);
        Decor<PortInnSignTile>(19, 13);
        Decor<PortBannerTile>(22, 13);
        Decor<PortKegRackTile>(3, 22);
        Decor<PortKegRackTile>(5, 22);
        for (int x = 7; x <= 13; x += 3)
            Decor<PortCounterTile>(x, 22, 1);
        Decor<PortFlowerBoxTile>(16, 22);
        Decor<PortNoticeBoardTile>(22, 22);
        Dining(32, 24, 4);
        Decor<PortKegRackTile>(47, 22);
        Decor<PortOvenTile>(50, 21);
    }

    private void NavigationCouncil()
    {
        HallShell();
        // The domed map gallery opens toward the telescopes to the west.
        Chamber(32, 53, 2, 12, sealedEnd: 53);
        Block<PortCorniceTrimBlock>(2, 12, 52);
        Window(36, 5, 4, 5);
        Window(45, 4, 5, 6);
        Decor<PortBedTile>(47, 10, 1);
        Decor<PortBookcaseTile>(34, 8);
        Decor<PortDraftingTable>(39, 9);
        Decor<PortChairTile>(38, 10, 1);
        Decor<PortFlowerBoxTile>(44, 10);
        Wall<PortBronzeDomeWall>(2, 3, 30, 9);
        for (int x = 4; x < 30; x += 6)
        {
            Window(x, 4, 4, 6);
            Decor<PortHarborLantern>(x + 1, 3);
        }
        Decor<PortTelescopeTile>(4, 9, 1);
        Decor<PortTelescopeTile>(13, 9);
        for (int x = 18; x <= 27; x += 3)
            Decor<PortBookcaseTile>(x, 8);
        Flight(17, 24, -1, 12, false);
        Arcade(18, 53, 12, 24, 2);
        Wall<PortBronzeDomeWall>(24, 16, 7, 8);
        Window(26, 16, 3, 4);
        Window(39, 15, 5, 6);
        Window(46, 15, 5, 6);
        Window(4, 16, 4, 6);
        Decor<PortNoticeBoardTile>(3, 22);
        Decor<PortBookcaseTile>(8, 20);
        Decor<PortBookcaseTile>(11, 20);
        Decor<PortBannerTile>(24, 14);
        Decor<PortBannerTile>(30, 14);
        Decor<PortTelescopeTile>(21, 21);
        Decor<PortShipWheelTile>(31, 22);
        Dining(37, 24, 4);
        Decor<PortBookcaseTile>(51, 20);
    }

    private void DesignStudio()
    {
        HallShell();
        // The drafting loft stops at the gantry. A full-height sail hangs
        // in the rigging bay between the stair and the designer's study.
        Chamber(2, 24, 2, 12, sealedEnd: 2);
        Block<PortTimberBeamBlock>(2, 12, 25);
        Window(5, 4, 5, 6);
        Window(15, 5, 5, 5);
        Decor<PortBedTile>(4, 10);
        Decor<PortBookcaseTile>(9, 8);
        Decor<PortChairTile>(13, 10, 1);
        Decor<PortDraftingTable>(14, 9);
        Decor<PortShipWheelTile>(20, 10);
        Wall<PortTimberWall>(2, 13, 24, 1);
        Window(6, 15, 6, 6);
        Window(16, 15, 7, 6);
        foreach (int x in new[] { 4, 10, 16, 22 })
            Decor<PortHarborLantern>(x, 13);
        Decor<PortLumberRackTile>(3, 22);
        Decor<PortRopeCoilTile>(6, 22);
        Decor<PortDraftingTable>(9, 21);
        Decor<PortChairTile>(13, 22);
        Decor<PortDraftingTable>(15, 21);
        Decor<PortChairTile>(19, 22);
        Decor<PortLumberRackTile>(21, 22);
        Block<PortStairPlatform>(27, 12, 20);
        Block<PortTimberBeamBlock>(47, 12, 7);
        Flight(50, 24, -1, 12, false);
        Wall<PortBalustradeWall>(25, 10, 29, 2);
        Window(45, 5, 6, 5);
        for (int i = 0; i < 15; i++)
            Wall<PortSailWall>(28, 4 + i, 4 + i / 2, 1);
        foreach (int x in new[] { 27, 41, 52 })
        {
            Wall<PortTimberWall>(x, 3, 1, 16);
            Block<PortTimberBeamBlock>(x, 3, 1, 4);
            // Each tapered knee has a continuous web up to the crossbeam.
            int dir = x == 52 ? -1 : 1;
            for (int j = 1; j <= 4; j++)
            {
                Block<PortTimberBeamBlock>(x + j * dir, 3, 1, 4 - j);
                Block<PortTimberBeamBlock>(x + j * dir, 7 - j, slope: dir > 0 ? SlopeUpLeft : SlopeUpRight);
            }
        }
        Block<PortTimberBeamBlock>(28, 3, 12);
        Block<PortTimberBeamBlock>(28, 19, 11);
        Chain(38, 4, 8);
        Chain(38, 13, 6);
        Decor<PortHarborLantern>(29, 20);
        Decor<PortHarborLantern>(37, 20);
        Decor<PortHarborLantern>(33, 4);
        Decor<PortHarborLantern>(47, 3);
        Decor<PortShipWheelTile>(48, 10);
        Decor<PortShipWheelTile>(51, 10);
        Decor<PortLumberRackTile>(31, 22);
        Decor<PortLumberRackTile>(34, 22);
        Decor<PortRopeCoilTile>(38, 22);
        Decor<PortCrateTile>(43, 22);
        Decor<PortCrateTile>(45, 22);
        Decor<PortRopeCoilTile>(51, 22);
    }
}
