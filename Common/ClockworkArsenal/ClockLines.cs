using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Content.Projectiles;

internal static class ClockLines
{
    internal static bool Hit(Rectangle box, Vector2 start, Vector2 end, float width)
    {
        float point = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), start, end, width, ref point);
    }

    internal static void Draw(Vector2 start, Vector2 end, Color color, float width = 2)
    {
        Vector2 delta = end - start;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, start - Main.screenPosition, null, color,
            delta.ToRotation(), new Vector2(0, .5f), new Vector2(delta.Length(), width), SpriteEffects.None);
    }

    internal static void Ring(Vector2 center, float radius, Color color)
    {
        Vector2 last = center + Vector2.UnitX * radius;
        for (int i = 1; i <= 24; i++)
        {
            Vector2 next = center + (i * MathHelper.TwoPi / 24).ToRotationVector2() * radius;
            Draw(last, next, color);
            last = next;
        }
    }
}
