using System;

namespace FracturedRefrain.Common.Hardmode;

// All inputs and outputs are UI units. Draw and hit testing share the same centers.
internal static class TicketLayout
{
    internal static (float X, float Y, float Scale) Dock(float width, float height, float avatarX, float avatarY)
    {
        float scale = Math.Min(1f, Math.Min((width - 32) / 480, (height - 32) / 232));
        float x = width - 16 - 480 * scale, y = height - 16 - 232 * scale;
        if (avatarY > y - 48 && avatarX > x - 36) y = 16;
        return (x, y, scale);
    }

    internal static int XAt(int i) => i == 2 ? 350 : 293 + 114 * i;
    internal static int YAt(int i) => i == 2 ? 206 : 171;
}
