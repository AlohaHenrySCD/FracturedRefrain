using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using Microsoft.Xna.Framework;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    internal const int HillWidth = 96, HillHeight = 60;
    internal static readonly Point QuayDoor = new(63, 23);
    internal static readonly Point InnDoor = new(75, 23);
    internal static readonly Point BeaconDoor = new(51, -3);

    // Local grade is y=31. The three streets share the original quay datum.
    private void BuildHill()
    {
        BuildLanding();
        BuildMarket();
        BuildWarehouse();
        BuildHillsideHouse();
        BuildTeaRoom();
        BuildSwitchback();
        BuildBeacon();
        Decor<PortPortalDoorTile>(QuayDoor.X, QuayDoor.Y);
        Decor<PortPortalDoorTile>(InnDoor.X, InnDoor.Y);
        Decor<PortPortalDoorTile>(BeaconDoor.X, BeaconDoor.Y);
    }

    private void BuildLanding()
    {
        Approach();
        Block<PortTimberBeamBlock>(4, 27, 12);
        foreach (int x in new[] { 4, 10, 15 })
            Block<PortTimberBeamBlock>(x, 28, 1, 3);
        Decor<PortBracketTile>(5, 28);
        Decor<PortBracketTile>(13, 28, 1);
        Decor<PortHarborLantern>(8, 28);
        Decor<PortHarborLantern>(11, 28);
        Wall<PortBalustradeWall>(4, 25, 9, 2);
        Decor<PortStreetLamp>(4, 23);
        Decor<PortCrateTile>(6, 25);
        Decor<PortCrateTile>(8, 25);
        Decor<PortBannerTile>(11, 24, 1);

        Quay(16, 68);
        for (int x = 17; x < 87; x += 10)
        {
            Drain(x);
            QuayLamp(x + 5);
        }
        Block<PortTimberBeamBlock>(84, 27, 8);
        Block<PortTimberBeamBlock>(84, 28, 1, 3);
        Block<PortTimberBeamBlock>(91, 28, 1, 3);
        Decor<PortBracketTile>(85, 28);
        Decor<PortBracketTile>(89, 28, 1);
        Decor<PortHarborLantern>(88, 28);
        for (int i = 0; i < 4; i++)
        {
            Block<PortLimestoneBlock>(92 + i, 27 + i, 1, 1, SlopeDownLeft);
            Block<PortQuayStoneBlock>(92 + i, 28 + i, 1, 3 - i);
        }
        Wall<PortBalustradeWall>(84, 25, 8, 2);
        Decor<PortStreetLamp>(91, 23);
        Decor<PortCrateTile>(86, 25);
        Decor<PortCrateTile>(88, 25);
    }

    private void HipRoof(int center, int beam, int radius, int height)
    {
        Block<PortTimberBeamBlock>(center - radius, beam, radius * 2 + 1);
        Block<PortTealShingleBlock>(center - radius, beam - 1, radius * 2 + 1);
        int ridge = radius - height + 1;
        Block<PortTealShingleBlock>(center - ridge, beam - height, 2 * ridge + 1);
        for (int i = 0; i < height - 1; i++)
        {
            int y = beam - height + i, dx = ridge + i + 1;
            Block<PortTealShingleBlock>(center - dx, y, 1, 1, SlopeDownRight);
            Block<PortTealShingleBlock>(center + dx, y, 1, 1, SlopeDownLeft);
            Block<PortTealShingleBlock>(center - dx, y + 1);
            Block<PortTealShingleBlock>(center + dx, y + 1);
            if (i < height - 2)
                Wall<PortTealRoofWall>(center - dx + 1, y + 1, 2 * dx - 1, 1);
        }
        Block<PortCorniceTrimBlock>(center - radius + 1, beam, 3);
        Block<PortCorniceTrimBlock>(center + radius - 3, beam, 3);
    }

    // Rooms sit between load-bearing jambs. Keep both sides of every door
    // free for its open alternate, including the side facing the promenade.
    private void RoomShell(int left, int right, int ceiling, int floor, int sealedEnd = -1)
    {
        Wall<PortPlasterWall>(left + 1, ceiling + 1, right - left - 1, floor - ceiling - 1);
        Wall<PortTimberWall>(left + 1, floor - 2, right - left - 1, 2);
        foreach (int x in new[] { left, right })
        {
            Block<PortLimestoneBlock>(x, ceiling + 1, 1, floor - ceiling - 5);
            Block<PortCorniceTrimBlock>(x, floor - 4);
            if (x == sealedEnd)
                Block<PortLimestoneBlock>(x, floor - 3, 1, 3);
            else
                Decor<PortDoorClosed>(x, floor - 3);
        }
        Decor<PortBracketTile>(left + 1, ceiling + 1);
        Decor<PortBracketTile>(right - 2, ceiling + 1, 1);
    }

    private void BuildMarket()
    {
        Block<PortCorniceTrimBlock>(12, 14, 35);
        Block<PortTimberBeamBlock>(12, 15, 22);
        RoomShell(14, 33, 15, 27);
        Wall<PortTimberWall>(24, 16, 1, 11);
        Decor<PortStarVineTile>(12, 16);
        foreach (int x in new[] { 17, 27 })
        {
            Wall<PortArchWindowWall>(x, 21, 3, 4);
            Decor<PortAwningTile>(x - 1, 19);
            Decor<PortAwningTile>(x + 2, 19);
            Decor<PortHarborLantern>(x + 1, 16);
        }
        Decor<PortHarborLantern>(22, 16);
        Decor<PortHarborLantern>(26, 16);
        Decor<PortBannerTile>(24, 16);
        Decor<PortCrateTile>(16, 25);
        Decor<PortCrateTile>(18, 25);
        Decor<PortTableTile>(26, 25);
        Decor<PortChairTile>(25, 25, 1);
        Decor<PortChairTile>(29, 25);
    }

    private void BuildWarehouse()
    {
        Block<PortCorniceTrimBlock>(52, 14, 32);
        Block<PortTimberBeamBlock>(58, 15, 26);
        RoomShell(58, 82, 15, 27);
        foreach (int x in new[] { 62, 66, 74, 78 })
            Wall<PortTimberWall>(x, 16, 1, 11);
        Wall<PortArchWindowWall>(69, 18, 3, 6);
        Wall<PortArchWindowWall>(75, 19, 3, 3);
        Decor<PortBannerTile>(64, 16);
        foreach (int x in new[] { 61, 67, 73, 79 })
            Decor<PortHarborLantern>(x, 16);
        Decor<PortCrateTile>(60, 25);
        Decor<PortCrateTile>(79, 25);
        Decor<PortTableTile>(69, 25);
        Decor<PortChairTile>(68, 25, 1);
        Decor<PortChairTile>(72, 25);
        Decor<PortBannerTile>(83, 16);
    }

    private void BuildHillsideHouse()
    {
        Wall<PortBalustradeWall>(12, 12, 4, 2);
        Decor<PortStreetLamp>(12, 10);
        HipRoof(23, 3, 9, 6);
        Decor<PortBannerTile>(22, -6, 1);
        RoomShell(16, 30, 3, 14);
        foreach (int x in new[] { 21, 25 })
            Wall<PortTimberWall>(x, 4, 1, 10);
        foreach (int x in new[] { 18, 26 })
            Wall<PortArchWindowWall>(x, 7, 3, 4);
        Wall<PortArchWindowWall>(22, 5, 3, 4);
        Decor<PortStarVineTile>(14, 4);
        Decor<PortStarVineTile>(31, 4);
        Decor<PortHarborLantern>(20, 4);
        Decor<PortHarborLantern>(26, 4);
        Decor<PortShadowArchTile>(22, 10);
        Decor<PortTableTile>(25, 12);
        Decor<PortChairTile>(28, 12);
    }

    private void BuildTeaRoom()
    {
        HipRoof(76, 5, 7, 5);
        RoomShell(70, 81, 5, 14);
        Wall<PortTimberWall>(75, 6, 1, 8);
        Wall<PortArchWindowWall>(72, 8, 3, 4);
        Wall<PortArchWindowWall>(77, 8, 3, 4);
        Decor<PortHarborLantern>(73, 6);
        Decor<PortHarborLantern>(78, 6);
        Decor<PortBannerTile>(75, 6);
        Decor<PortTableTile>(74, 12);
        Decor<PortChairTile>(73, 12, 1);
        Decor<PortChairTile>(77, 12);
        Decor<PortStarVineTile>(82, 6);
        Wall<PortBalustradeWall>(82, 12, 2, 2);
        Decor<PortStreetLamp>(83, 10);
    }

    private void BuildSwitchback()
    {
        Block<PortStairPlatform>(47, 14, 4);
        Block<PortCorniceTrimBlock>(33, 1, 6);
        Block<PortStairPlatform>(40, 1, 4);
        Block<PortCorniceTrimBlock>(44, 1, 25);
        Wall<PortBalustradeWall>(34, 25, 5, 2);
        Wall<PortBalustradeWall>(44, 25, 14, 2);
        Wall<PortBalustradeWall>(31, 12, 16, 2);
        Wall<PortBalustradeWall>(52, 12, 18, 2);
        BridgeFlight(39, 27, 1);
        BridgeFlight(51, 14, -1);
        Decor<PortStreetLamp>(37, 23);
        Decor<PortStreetLamp>(53, 10);
        Decor<PortStreetLamp>(32, 10);

        // Side vaults over the approach, stopping short of the sloped platforms.
        Block<PortLimestoneBlock>(34, 15, 12);
        Block<PortLimestoneBlock>(34, 16, 2, 4);
        Block<PortCorniceTrimBlock>(34, 20, 2);
        Wall<PortTimberWall>(34, 21, 2, 6);
        Block<PortLimestoneBlock>(36, 16, 1, 2);
        Block<PortLimestoneBlock>(36, 18, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(37, 16, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(44, 16, 1, 1, SlopeUpRight);
        Decor<PortStarVineTile>(34, 21);
        Decor<PortHarborLantern>(40, 16);
        Decor<PortHarborLantern>(43, 16);
        Decor<PortStarVineTile>(38, 16);
        Block<PortLimestoneBlock>(45, 2, 24);
        Block<PortLimestoneBlock>(46, 3, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(51, 3, 2, 4);
        Block<PortCorniceTrimBlock>(51, 7, 2);
        Wall<PortTimberWall>(52, 8, 1, 6);
        Block<PortLimestoneBlock>(50, 3, 1, 1, SlopeUpRight);
        Decor<PortHarborLantern>(48, 3);

        // The central belvedere is open through to the sea.
        Block<PortLimestoneBlock>(66, 3, 2, 4);
        Block<PortCorniceTrimBlock>(66, 7, 2);
        Wall<PortTimberWall>(66, 8, 2, 6);
        foreach (int x in new[] { 53, 65 })
            Block<PortLimestoneBlock>(x, 3, 1, 3);
        Block<PortLimestoneBlock>(53, 6, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(65, 6, 1, 1, SlopeUpRight);
        Block<PortLimestoneBlock>(54, 3, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(64, 3, 1, 1, SlopeUpRight);
        Decor<PortStarVineTile>(55, 3);
        Decor<PortStarVineTile>(62, 3);
        Decor<PortHarborLantern>(57, 3);
        Decor<PortHarborLantern>(61, 3);
        Block<PortCorniceTrimBlock>(58, 2, 3);
        Decor<PortBannerTile>(59, 3);
        Decor<PortTableTile>(58, 12);
        Decor<PortChairTile>(57, 12, 1);
        Decor<PortChairTile>(61, 12);
        Decor<PortHarborLantern>(66, 8);
    }

    private void BridgeFlight(int foot, int street, int direction)
    {
        int X(int offset) => foot + direction * offset;
        for (int i = 0; i < 13; i++)
        {
            int y = street - i - 1;
            Block<PortStairPlatform>(X(i), y, 1, 1, direction > 0 ? SlopeDownRight : SlopeDownLeft);
            Wall<PortBalustradeWall>(X(i), y - 2, 1, 2);
            Wall<PortPlasterWall>(X(i), y, 1, System.Math.Min(i + 1, 4));
        }

        // The facing follows the treads. Only the crown and springers are
        // solid, so players can drop through the flights and cross below.
        int left = System.Math.Min(X(8), X(18));
        int shoulder = System.Math.Min(X(13), X(18));
        int deck = street - 13;
        Block<PortLimestoneBlock>(shoulder, street - 12, 6, 5);
        // A projecting cap and a pier under each lamp mark the return landing.
        Block<PortLimestoneBlock>(X(14), deck);
        Block<PortCorniceTrimBlock>(System.Math.Min(X(13), X(15)), deck + 1, 3);
        Block<PortCorniceTrimBlock>(X(14), deck + 4);
        Block<PortTimberBeamBlock>(X(14), deck + 2, 1, 2);
        for (int i = 9; i <= 12; i++)
        {
            Block<PortLimestoneBlock>(X(i), street - i + 2, 1, 1, direction > 0 ? SlopeDownRight : SlopeDownLeft);
            Block<PortLimestoneBlock>(X(i), street - i + 3);
        }
        Block<PortLimestoneBlock>(X(16), street - 7);
        Block<PortLimestoneBlock>(System.Math.Min(X(17), X(18)), street - 7, 2, 2);
        Block<PortLimestoneBlock>(left + 2, street - 6, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(left + 3, street - 7, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(left + 7, street - 7, 1, 1, SlopeUpRight);
        Block<PortLimestoneBlock>(left + 8, street - 6, 1, 1, SlopeUpRight);
        foreach (int x in new[] { left, left + 9 })
        {
            Block<PortCorniceTrimBlock>(x, street - 5, 2);
            Wall<PortTimberWall>(x, street - 4, 2, 4);
        }
        Block<PortCorniceTrimBlock>(left + 4, street - 8, 3);
        Decor<PortHarborLantern>(left + 5, street - 7);
        Decor<PortStarVineTile>(System.Math.Min(X(8), X(9)), street - 4);
    }

    private void BuildBeacon()
    {
        Wall<PortBalustradeWall>(33, -1, 36, 2);
        Decor<PortStreetLamp>(37, -3);
        Decor<PortStreetLamp>(68, -3);
        Block<PortTimberBeamBlock>(41, -9, 14);
        Wall<PortPlasterWall>(44, -8, 20, 9);
        Wall<PortTimberWall>(44, -1, 20, 2);
        Wall<PortTimberWall>(49, -8, 1, 9);
        Wall<PortTimberWall>(54, -8, 1, 9);
        Block<PortLimestoneBlock>(44, -8, 1, 5);
        Block<PortCorniceTrimBlock>(44, -3);
        Decor<PortDoorClosed>(44, -2);
        Wall<PortArchWindowWall>(45, -6, 3, 5);
        Decor<PortStarVineTile>(41, -8);
        Decor<PortBracketTile>(45, -8);
        Decor<PortHarborLantern>(47, -8);
        Decor<PortHarborLantern>(50, -8);
        Decor<PortHarborLantern>(54, -8);
        Decor<PortBannerTile>(52, -8);
        Decor<PortTableTile>(46, -1);
        Decor<PortChairTile>(49, -1);

        for (int i = 0; i < 10; i++)
        {
            Block<PortStairPlatform>(55 + i, -9 + i, 1, 1, SlopeDownLeft);
            Wall<PortBalustradeWall>(55 + i, -11 + i, 1, 2);
        }
        Block<PortStairPlatform>(56, -9, 4);
        Block<PortTimberBeamBlock>(60, -9, 5);
        Wall<PortTimberWall>(64, -8, 1, 7);
        Wall<PortArchWindowWall>(56, -5, 3, 4);
        Decor<PortHarborLantern>(63, -8);
        Decor<PortCrateTile>(56, -1);
        Decor<PortCrateTile>(58, -1);

        Wall<PortBalustradeWall>(41, -11, 24, 2);
        Decor<PortStreetLamp>(41, -13);
        Decor<PortStreetLamp>(64, -13);
        HipRoof(53, -18, 8, 7);
        Wall<PortPlasterWall>(48, -17, 11, 8);
        Wall<PortTimberWall>(48, -10, 11, 1);
        foreach (int x in new[] { 47, 59 })
        {
            Block<PortLimestoneBlock>(x, -17, 1, 3);
            Block<PortCorniceTrimBlock>(x, -14);
            Wall<PortTimberWall>(x, -13, 1, 4);
        }
        foreach (int x in new[] { 49, 53, 57 })
            Wall<PortTimberWall>(x, -17, 1, 8);
        Wall<PortArchWindowWall>(50, -16, 3, 6);
        Wall<PortArchWindowWall>(54, -16, 3, 6);
        Decor<PortBracketTile>(48, -17);
        Decor<PortBracketTile>(57, -17, 1);
        Decor<PortHarborLantern>(50, -17);
        Decor<PortHarborLantern>(53, -17);
        Decor<PortHarborLantern>(56, -17);
        Decor<PortBannerTile>(45, -17);
        Decor<PortBannerTile>(61, -17);
        Decor<PortStreetLamp>(53, -29);
        Decor<PortBannerTile>(52, -28, 1);
    }
}
