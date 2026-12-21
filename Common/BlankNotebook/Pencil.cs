using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Common.BlankNotebook;

// All sketch geometry is expressed in world pixels, including the collision paths.
internal static class Pencil
{
    internal static readonly Color Draft = new(206, 205, 196);
    internal static readonly Color Paper = new(255, 249, 223);
    internal static readonly Color Lead = new(43, 39, 45);
    internal static readonly Color Red = new(249, 55, 66);

    internal static void Line(Vector2 start, Vector2 end, Color color, float width = 3)
    {
        Vector2 delta = end - start;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, start - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0, .5f),
            new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }

    internal static void Stroke(Vector2 start, Vector2 end, float width, Color? color = null)
    {
        Line(start, end, Paper, width + 4);
        Line(start, end, color ?? Lead, width);
    }

    internal static void Dash(Vector2 start, Vector2 end, Color? color = null, float width = 3)
    {
        float length = Vector2.Distance(start, end);
        Vector2 unit = (end - start).SafeNormalize(Vector2.Zero);
        for (float i = 0; i < length; i += 22)
        {
            Vector2 a = start + unit * i, b = start + unit * Math.Min(i + 13, length);
            Line(a, b, Lead * .65f, width + 2);
            Line(a, b, color ?? Draft, width);
        }
    }

    internal static void Ring(Vector2 center, float radius, Color color, float progress = 1, bool dotted = false)
    {
        const int steps = 64;
        Vector2 Point(float i) => center + (i * MathHelper.TwoPi / steps - MathHelper.PiOver2).ToRotationVector2() * radius;
        for (int i = 0; i < steps * progress; i += dotted ? 2 : 1)
            Line(Point(i), Point(i + 1), color, dotted ? 3 : 5);
    }

    internal static bool Touches(Rectangle box, Vector2 a, Vector2 b, float width)
    {
        float point = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), a, b, width, ref point);
    }
}
