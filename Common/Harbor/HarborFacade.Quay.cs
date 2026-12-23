using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborFacade
{
    // Texture bounds in world pixels. A texel spans two pixels. The factory is
    // called only when a client first sees this part of the quay.
    internal readonly record struct Scene(Rectangle Bounds, Func<HarborFacade> Paint);

    private static Scene At(int x, int floor, int width, int height, Func<HarborFacade> paint) =>
        new(new Rectangle(x * 16, floor * 16 - height * 2, width * 2, height * 2), paint);

    private static Scene Row(int x, int floor, int width, int height, int style) =>
        At(x, floor, width * 8, height * 8 + 56, () => BlockHouse(width, height, style));

    internal static readonly Scene[] Quay =
    [
        At(3411, HarborMap.Ground, 896, 552, Boathouse),
        // The deck begins 62 tiles into the jetty texture, 18 above its base.
        At(HarborMap.PierStart - 62, HarborMap.Ground + 18, 1584, 720, Jetty),
        At(3146, HarborMap.Ground, 168, 133, () => YardMarket(0)),
        At(3327, HarborMap.Ground, 168, 133, () => YardMarket(1)),
        Row(3167, 972, 30, 29, 1),
        Row(3200, 972, 8, 15, 4),
        Row(3051, 972, 39, 22, 2),
        Row(3263, 1008, 30, 25, 4),
        Row(3133, 1008, 30, 32, 1),
        Row(3170, 936, 46, 34, 3),
        Row(3216, 936, 16, 22, 4)
    ];
}
