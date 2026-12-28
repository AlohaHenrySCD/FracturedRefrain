namespace FracturedRefrain.Common.Players;

internal static class SkyMotion
{
    internal static bool Flying(float time, int maxTime, bool brooch, int jump) =>
        time > 0 && (time < maxTime || brooch && jump <= 0);

    internal static float Badge(float speed, bool mounted, bool pulley, int hook) =>
        System.MathF.Abs(speed) > .5f && !mounted && !pulley && hook < 0 ? .14f : .08f;
}
