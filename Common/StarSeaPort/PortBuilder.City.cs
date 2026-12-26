using System;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using Microsoft.Xna.Framework;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed partial class StarSeaPortPrototypeBuilder
{
    // Outdoor plans use world X and street-relative Y. The old twin houses
    // and the five-span terrace keep their prototype datum (street at row 27).
    internal static void BuildPort(PortBlueprint plan = null)
    {
        var port = new StarSeaPortPrototypeBuilder(Grade, plan);
        port.Seawall(1269, 1735);
        port.Seawall(1855, 1952);
        port.WesternBasin();
        port.MarketStreet();
        new StarSeaPortPrototypeBuilder(Market, plan).TwinHouses();
        port.CentralHill();
        port.EastSlope();
        port.Shipyard();
        new StarSeaPortPrototypeBuilder(Inn, plan).TravellersInn();
        new StarSeaPortPrototypeBuilder(Council, plan).NavigationCouncil();
        new StarSeaPortPrototypeBuilder(Studio, plan).DesignStudio();
        foreach (int x in new[] { Reefs[0], Reefs[3] })
        {
            int y = Bed(x) - Street - 1;
            port.Block<PortQuayStoneBlock>(x - 1, y, 3, 3);
            port.Block<PortBronzeGiltBlock>(x, y - 1);
            port.Decor<PortStreetLamp>(x, y - 5);
        }
    }

    private void Seawall(int start, int end)
    {
        var quay = new StarSeaPortPrototypeBuilder(new Point(0, Street - 27), plan);
        quay.Quay(start, end - start + 1);
        Block<PortQuayStoneBlock>(start, 4, end - start + 1, 4);
        for (int x = start + 2; x <= end - 7; x += 13)
        {
            quay.Drain(x);
            quay.QuayLamp(x + 6);
            Block<PortCorniceTrimBlock>(x - 1, 4, 5);
        }
        for (int x = start; x < end; x += 13)
            Block<PortQuayStoneBlock>(x, 8, 2, 24 + x % 7);
    }

    private void Pier(int left, int right, bool channel = false)
    {
        Block<PortTimberBeamBlock>(left, 0, right - left + 1);
        int count = (right - left) / 8;
        int post = left;
        for (int i = 0; i <= count; i++)
        {
            int x = left + (right - left) * i / count;
            if (channel)
                Wall<PortTimberWall>(x, 1, 1, 7);
            Block<PortTimberBeamBlock>(x, channel ? 8 : 1, 1, channel ? 6 : 13);
            if (i > 0)
            {
                Decor<PortBracketTile>(post + 1, 1);
                Decor<PortBracketTile>(x - 2, 1, 1);
                Decor<PortHarborLantern>((post + x) / 2, 1);
            }
            post = x;
        }
    }

    private void Chain(int x, int y, int length) => Block<PortHoistChain>(x, y, 1, length);

    private void Window(int x, int y, int width, int height)
    {
        Wall<PortArchWindowWall>(x, y + 1, width, height - 1);
        Wall<PortArchWindowWall>(x + 1, y, width - 2, 1);
    }

    private void Dining(int x, int floor, int length = 1)
    {
        Decor<PortChairTile>(x, floor - 2, 1);
        for (int i = 0; i < length; i++)
            Decor<PortTableTile>(x + 1 + i * 3, floor - 2);
        Decor<PortChairTile>(x + 1 + length * 3, floor - 2);
    }

    private void Chamber(int left, int right, int ceiling, int floor, int sealedEnd = -1)
    {
        Block<PortTimberBeamBlock>(left, ceiling, right - left + 1);
        RoomShell(left, right, ceiling, floor, sealedEnd);
        Wall<PortTimberWall>(left + 1, ceiling + 1, right - left - 1, 1);
        Decor<PortHarborLantern>(left + 4, ceiling + 1);
        Decor<PortHarborLantern>(right - 4, ceiling + 1);
    }

    // Two rows of stone carry each terrace. The springers fade into passable
    // timber posts below the impost, leaving a continuous path at the foot.
    private void Arcade(int left, int right, int deck, int floor, int bays)
    {
        Block<PortCorniceTrimBlock>(left, deck, right - left + 1);
        Block<PortLimestoneBlock>(left, deck + 1, right - left + 1);
        Wall<PortBalustradeWall>(left, floor - 2, right - left + 1, 2);
        int prev = left;
        for (int i = 0; i <= bays; i++)
        {
            int x = left + (right - left - 1) * i / bays;
            Block<PortLimestoneBlock>(x, deck + 2, 2, floor - deck - 8);
            Block<PortCorniceTrimBlock>(x, floor - 6, 2);
            Wall<PortTimberWall>(x, floor - 5, 2, 5);
            if (i % 2 == 0 && i > 0 && i < bays)
                Decor<PortStarVineTile>(x, floor - 5);
            if (i != 0)
            {
                int mid = (prev + x + 1) / 2;
                int shoulder = Math.Min(4, (x - prev - 3) / 2);
                for (int j = 0; j < shoulder; j++)
                {
                    int h = (shoulder - j - 1) * (shoulder - j - 1) / 4;
                    foreach (int side in new[] { -1, 1 })
                    {
                        int ix = side < 0 ? prev + 2 + j : x - 1 - j;
                        Block<PortLimestoneBlock>(ix, deck + 2, 1, h);
                        Block<PortLimestoneBlock>(ix, deck + h + 2, slope: side < 0 ? SlopeUpLeft : SlopeUpRight);
                    }
                }
                Block<PortCorniceTrimBlock>(mid - 1, deck + 1, 3);
                Decor<PortHarborLantern>(mid, deck + 2);
            }
            prev = x;
        }
    }

    // The last five treads pass through a platform hatch. Keep this aperture
    // clear when placing railings, stairs on the level above, and landing lamps.
    private void Flight(int foot, int floor, int dir, int rise, bool stone = true)
    {
        int top = floor - rise;
        for (int i = 0; i < rise; i++)
        {
            int x = foot + dir * i, y = floor - 1 - i;
            if (stone)
            {
                Wall<PortPlasterWall>(x, y, 1, Math.Min(3, i + 1));
                Wall<PortBalustradeWall>(x, y - 2, 1, 2);
                if (i > 2)
                    Wall<PortRecessStoneWall>(x, y + 3, 1, 1);
            }
            else
                Wall<PortTimberWall>(x, y, 1, 1);
            if (i >= rise - 5 && i < rise - 1)
                Block<PortStairPlatform>(x, top);
            Block<PortStairPlatform>(x, y, slope: dir > 0 ? SlopeDownRight : SlopeDownLeft);
        }
    }

    private void Cupola(int cx, int baseY, int radius, int height, bool flag = true)
    {
        Block<PortBronzeGiltBlock>(cx - radius, baseY, radius * 2 + 1);
        Block<PortTimberBeamBlock>(cx - radius - 1, baseY + 1, radius * 2 + 3);
        int old = radius;
        for (int h = 1; h <= height; h++)
        {
            int half = (int)Math.Round(radius * Math.Sqrt(1 - h * h / (double)(height * height)));
            int y = baseY - h;
            if (half > 0)
                Wall<PortBronzeDomeWall>(cx - half + 1, y, half * 2 - 1, 1);
            foreach (int sign in new[] { -1, 1 })
            {
                Block<PortBronzeGiltBlock>(cx + sign * half, y);
                for (int i = half + 1; i < old; i++)
                    Block<PortBronzeGiltBlock>(cx + sign * i, y);
                if (half >= 3)
                    Block<PortBronzeGiltBlock>(cx + sign * (half * 3 / 5), y);
            }
            Block<PortBronzeGiltBlock>(cx, y);
            old = half;
        }
        int crown = baseY - height;
        Block<PortBronzeGiltBlock>(cx - 1, crown - 1, 3);
        Block<PortBronzeGiltBlock>(cx, crown - 2);
        if (flag)
            Decor<PortBannerTile>(cx, crown - 5, 1);
        else
            Decor<PortStreetLamp>(cx, crown - 6);
    }
}
