using System;

namespace FracturedRefrain.Common.Hardmode;

internal static class JournalLayout
{
    // Measurements are in logical UI units. Keep the original text area when the footer is absent.
    internal static (float Body, float Tip) Fit(int width, int height,
        float bodyWidth, float bodyHeight, float tipWidth, float tipHeight)
    {
        float Scale(float w, float h, int available) => Math.Min(.9f,
            Math.Min((width - 32) / Math.Max(1, w), Math.Max(1, available) / Math.Max(1, h)));

        if (tipWidth <= 0) return (Scale(bodyWidth, bodyHeight, height - 80), 0);
        return (Scale(bodyWidth, bodyHeight, height - 110), Scale(tipWidth, tipHeight, 24));
    }
}
