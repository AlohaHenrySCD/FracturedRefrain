using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.CursedForest;

// All anchors are tile coordinates. Y denotes the first solid row below a character.
internal static class ForestMap
{
    internal const int Width = 1600, Height = 1000, Floor = 450;
    internal const int Village = 250, West = 410, Hollow = 590, Root = 795, Mask = 817, East = 1200, Shore = 1360;
    internal const int Canopy = 320, Altar = 855, Sky = 110;
    internal const int TunnelLeft = 1170, TunnelRight = 1230, WaterLine = 450, PoolBottom = 468;

    internal static Vector2 Feet(int x, int y = Floor) => new(x * 16 + 8, y * 16);
    internal static bool InArena(Vector2 point) => point.X > West * 16 && point.X < East * 16
        && point.Y >= Sky * 16 && point.Y < (PoolBottom + 5) * 16;
}
