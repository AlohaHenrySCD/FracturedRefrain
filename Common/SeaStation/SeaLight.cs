using System;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.SeaStation;

internal static class SeaLight
{
    private static readonly (float Time, Vector4 Light)[] Keys =
    [
        (0, new(0f, 0f, 0f, 0.24f)),
        (4, new(0.16f, 0.12f, 0.46f, 0.14f)),
        (9, new(0.92f, 0f, 0.08f, 0f)),
        (17, new(1f, 0f, 0f, 0f)),
        (25, new(0.94f, 0.06f, 0f, 0f)),
        (34, new(0.5f, 0.42f, 0.08f, 0f)),
        (41, new(0.035f, 0.915f, 0.05f, 0f)),
        (48, new(0f, 0.71f, 0.29f, 0f)),
        (56, new(0f, 0.06f, 0.94f, 0f)),
        (64, new(0f, 0f, 0.57f, 0.43f)),
        (74, new(0f, 0f, 0.04f, 0.96f)),
        (80, new(0f, 0f, 0f, 0.92f)),
        (88, new(0f, 0f, 0f, 0.3f)),
        (96, new(0f, 0f, 0f, 0f)),
        (113, new(0f, 0f, 0f, 0f)),
        (120, new(0f, 0f, 0f, 0.24f)),
    ];

    internal static float Smooth(float a, float b, float t)
        => MathHelper.SmoothStep(0, 1, Math.Clamp((t - a) / (b - a), 0, 1));

    internal static Vector4 Weights(float t)
    {
        static float Ramp(float z, float k) => z <= -k ? 0 : z >= k ? z : (z + k) * (z + k) / (4 * k);
        Vector4 light = Keys[0].Light;
        for (int i = 1; i < Keys.Length; i++)
        {
            var a = Keys[i - 1];
            var b = Keys[i];
            float width = b.Time - a.Time;
            float k = Math.Min(3.4f, .51f * width);
            float f = (Ramp(t - a.Time, k) - Ramp(t - b.Time, k)) / width;
            light += (b.Light - a.Light) * f;
        }
        if (t > 17 && t < 103) return light;
        if (t >= 103) t -= 120;
        float dawn = Smooth(-10.5f, 7.4f, t);
        float first = Smooth(-4.2f, 10.5f, t);
        float day = Smooth(1, 17, t);
        var east = new Vector4(day, 0, first * (1 - day), dawn * (1 - first) * (1 - day));
        return Vector4.Lerp(east, light, Smooth(14, 17, t));
    }

    internal static float Night(Vector4 w) => Math.Clamp(1 - w.X - w.Y - w.Z - w.W, 0, 1);
    internal static float Dawn(float t) => Smooth(-10, 1, t) * (1 - Smooth(1, 11, t));
}
