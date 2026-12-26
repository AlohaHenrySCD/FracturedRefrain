using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using static FracturedRefrain.Common.CursedForest.ForestPuppet;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class HangingMan
{
    private const int Shatter = Reclaim + 9;

    private void DrawLanding(SpriteBatch batch, Vector2 center, Vector2 floor)
    {
        bool last = Move == Act.Farewell;
        float ropes = 1 - Ease(Age / (last ? 34f : 20f)) + (last ? 0 : Ease((Age - Reclaim) / 25f));
        if (ropes > 0)
            DrawStrands(batch, center - Vector2.UnitY * 18, ropes);

        // A distant partner sees the same plea inside a ring of falling leaves.
        // Do not seize either player's camera, move the NPC or project any attacks.
        Vector2 screen = new(Main.screenWidth * .5f, Main.screenHeight * .5f);
        Vector2 extent = screen / (Main.GameViewMatrix?.Zoom ?? Vector2.One);
        Vector2 distance = center - screen;
        float beyond = Math.Max(Math.Abs(distance.X) - extent.X, Math.Abs(distance.Y) - extent.Y);
        if (beyond < 100)
            DrawFallenMan(batch, center, floor, ropes, 1);
        if (beyond < 88 || Age < Impact - 21)
            return;

        float opacity = Ease((beyond - 88) / 100f) * Ease((Age - Impact + 21) / 21f)
            * (1 - Ease((Age - Duration + 15) / 15f));
        Vector2 echo = screen - Vector2.UnitX * (NPC.spriteDirection * extent.X * .37f);
        float rise = last ? 0 : Ease((Age - Reclaim) / 34f);
        Vector2 ghost = echo - Vector2.UnitY * (104 * (1 - Ease((Age - Impact + 21) / 21f)) + 104 * rise);
        Piece(batch, 12, echo, 0, new Vector2(2.9f), new Color(255, 127, 58, 0) * (.31f * opacity));
        Piece(batch, 8, echo, Age * .009f, new Vector2(2.75f), Color.White * (.75f * opacity));
        for (int i = 0; i < 13; i++)
        {
            float a = i * 2.4f + Age * .015f;
            Piece(batch, 10, echo + a.ToRotationVector2() * (141 + i % 4 * 8), a, new Vector2(.8f), Ivory * opacity);
        }
        DrawFallenMan(batch, ghost, echo, ropes, opacity);
    }

    private void DrawFallenMan(SpriteBatch batch, Vector2 center, Vector2 floor, float ropes, float opacity)
    {
        bool last = Move == Act.Farewell;
        int t = Age - Reclaim;
        if (!last && t > -42)
            DrawHand(batch, center, floor, t, opacity, front: false);

        float reach = last ? 0 : Ease((Age - Impact - 10) / 35f) * (1 - Ease(t / 17f));
        float dissolve = last ? Ease((Age - Impact) / 22f) : 0;
        float shock = last ? 0 : 1 - Ease(Math.Abs(Age - Shatter) / 13f);
        float lag = Math.Clamp((PositionAt(Age - 3) - PositionAt(Age)).X * .22f, -17, 17);
        int mask = last || Age >= Shatter ? 3 : 2;
        float kneel = last ? 0 : Ease((Age - Impact + 3) / 9f) * (1 - Ease((Age - Impact - 23) / 54f));
        Draw(batch, center, NPC.spriteDirection, 1, lag, (1 - reach) * ropes, 0, reach, dissolve,
            shock, ropes, mask, opacity: opacity, kneel: kneel);

        if (last)
        {
            if (Age >= Impact)
                DrawLeaves(batch, center, Age - Impact, opacity);
            return;
        }
        if (t > -42)
            DrawHand(batch, center, floor, t, opacity, front: true);
        int elapsed = Age - Shatter;
        if (elapsed is >= 0 and < 31)
        {
            Vector2 maskAt = center - Vector2.UnitY * 38;
            float fade = opacity * (1 - Ease(elapsed / 30f));
            Piece(batch, 13, maskAt, 0, new Vector2(3.5f, .7f), new Color(255, 230, 171, 0) * fade);
            for (int i = 0; i < 11; ++i)
            {
                Vector2 pos = maskAt + (i * 2.4f).ToRotationVector2() * (elapsed * (3 + i % 5))
                    + Vector2.UnitY * (elapsed * elapsed * .14f);
                Branch(batch, Sprite.Shard, pos, elapsed * .29f + i, new Vector2(.42f + i % 3 * .25f), Ivory * fade);
            }
        }
    }

    private static void DrawHand(SpriteBatch batch, Vector2 center, Vector2 floor, int t, float opacity, bool front)
    {
        float emerge = Ease((t + 42) / 34f);
        float close = Ease((t + 12) / 17f) * (1 - Ease((t - 18) / 17f));
        float fade = opacity * emerge * (1 - Ease((t - 29) / 22f));
        if (fade <= 0)
            return;
        Color tint = Color.White * fade;
        Vector2 palm = center + new Vector2(0, 98 - 39 * emerge);
        float size = .42f + .58f * emerge;
        if (front)
        {
            // Thumb and two near claws fold in front of the torso.
            Vector2 thumb = palm + new Vector2(66, -25) * size;
            Finger(batch, thumb, .67f - close * 2.08f, -.4f - close * 1.22f, size * .9f, .91f, tint, -1);
            return;
        }

        Vector2 root = floor + Vector2.UnitY * 74;
        float length = root.Y - palm.Y;
        for (float d = 0; d < length; d += 120)
        {
            float segment = Math.Min(125, length - d);
            Vector2 at = palm + new Vector2(7 * MathF.Sin(d * .08f + t * .15f), d + segment * .5f);
            Branch(batch, Sprite.Wrist, at, 0, new Vector2(1.43f, segment / 128), tint);
        }
        for (int k = 0; k < 4; k++)
        {
            int side = k < 2 ? -1 : 1;
            bool outer = k is 0 or 3;
            float fan = outer ? .74f : .25f;
            Vector2 knuckle = palm + new Vector2((k - 1.5f) * 45, outer ? -15 : -42) * size;
            float curl = Math.Clamp(close + (k * .05f - .08f), 0, 1);
            Finger(batch, knuckle, side * (fan - .39f * curl), side * (fan * .64f - 1.25f * curl),
                size * (outer ? .93f : 1.12f), 1.04f, tint, -side);
        }
        Branch(batch, Sprite.Palm, palm, 0, new Vector2(1.54f * size), tint);
        Piece(batch, 12, palm, 0, new Vector2(2.3f * size), new Color(229, 52, 21, 0) * (.39f * fade));
    }

    private static void Finger(SpriteBatch batch, Vector2 start, float baseAngle, float tipAngle,
        float length, float width, Color tint, int facing)
    {
        Vector2 joint = start - Vector2.UnitY.RotatedBy(baseAngle) * (86 * length);
        Branch(batch, Sprite.Joint, start, baseAngle, new Vector2(width, length), tint, facing);
        Branch(batch, Sprite.Claw, joint, tipAngle, new Vector2(width, .88f * length), tint, facing);
    }

    private static void DrawLeaves(SpriteBatch batch, Vector2 center, int age, float opacity)
    {
        float fade = opacity * (1 - Ease((age - 24) / 12f));
        for (int i = 0; i < 44; i++)
        {
            float angle = i * 2.4f + age * .13f;
            Vector2 p = center + new Vector2(MathF.Sin(i * 3.7f) * age * 4,
                Math.Min(36, 14 - (4 + i * .13f) * age + age * age * .22f));
            Piece(batch, 10, p, angle, new Vector2(.4f + i % 4 * .16f),
                Color.Lerp(Amber, Ivory, i % 4 * .18f) * fade);
        }
    }
}
