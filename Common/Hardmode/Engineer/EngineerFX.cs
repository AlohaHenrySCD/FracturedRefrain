using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// All positions are screen space. Zero alpha adds light in Terraria's
// premultiplied sprite batch without changing render state.
internal static class EngineerFX
{
    internal static void Glow(Vector2 center, float radius, Color color)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var glow))
            Light(glow, center, radius, color, 0);
    }

    internal static void Star(Vector2 center, float radius, Color color, float angle = 0f)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            Light(star, center, radius, color, angle);
    }

    private static void Light(Texture2D texture, Vector2 center, float radius, Color color, float angle)
    {
        color.A = 0;
        Main.spriteBatch.Draw(texture, center, null, color, angle, texture.Size() / 2,
            radius * 2 / texture.Width, SpriteEffects.None, 0);
    }

    internal static void Line(Vector2 start, Vector2 end, float width, Color color)
    {
        Vector2 span = end - start;
        color.A = 0;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), color, span.ToRotation(),
            new Vector2(0, .5f), new Vector2(span.Length(), width), SpriteEffects.None, 0);
    }
}
