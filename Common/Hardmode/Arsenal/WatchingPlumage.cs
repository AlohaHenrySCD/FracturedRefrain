using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// Only called from the two client PreDraw hooks. All distances are in world pixels.
internal static class WatchingPlumage
{
    private static readonly Color Teal = new(48, 207, 222);
    private static readonly Color Gold = new(255, 181, 46);

    internal static void Release(Vector2 at, float bearing, int left, int eyes)
    {
        Vector2 aim = bearing.ToRotationVector2();
        Vector2 across = new(-aim.Y, aim.X);
        float age = 22 - left;
        for (int i = 0; i < eyes; i++)
        {
            Vector2 origin = ExpeditionArray.EyeOrigin(at, bearing, i);
            if (origin != at) Eye(origin, bearing, age - 4 * (i + 1), left);
        }
        float open = Math.Max(0, 1 - age / 9);
        for (int i = eyes == 1 ? -2 : -1; i <= (eyes == 3 ? 0 : 1); i++)
        {
            Vector2 root = at + aim * (18 - 5 * Math.Abs(i)) + across * (i * 19);
            if (open > 0)
            {
                Vector2 tip = at + aim * (42 - 5 * Math.Abs(i)) + across * (i * (4 + 9 * open));
                Streak(root, tip, 13, Teal, .48f * open);
            }
            Vector2 drift = root + Vector2.UnitY * (age * age * .045f)
                + Vector2.UnitX * (4 * MathF.Sin(i * 2 + age * .21f));
            Streak(drift - aim * 7, drift, 7, Teal, .3f * left / 22);
        }
    }

    private static void Eye(Vector2 at, float bearing, float age, int left)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom)) return;
        float open = Math.Clamp(1 + age / 4, 0, 1) * Math.Min(1, left / 6f);
        float fire = age < 0 ? 0 : Math.Max(0, 1 - age / 7);
        float angle = MathF.Sin(bearing) * .26f;
        Vector2 axis = angle.ToRotationVector2();
        Vector2 up = new(axis.Y, -axis.X);
        Vector2 lid = up * (open * 11);
        Glow(at, 66 + 19 * fire, Teal, .28f * open);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 corner = at + axis * (23 * side);
            Quill(corner, at + lid + axis * (3 * side), 12, Gold, .76f * open);
            Quill(corner, at - lid * .8f + axis * (3 * side), 9, Teal, .7f * open);
        }
        if (open <= 0) return;
        Vector2 center = at - Main.screenPosition;
        Main.EntitySpriteDraw(bloom, center, null, new Color(13, 15, 39) * open,
            angle, bloom.Size() * .5f, new Vector2(52, 29 * open) / bloom.Size(), SpriteEffects.None);
        Glow(at, 29 * open, Gold, .92f);
        Glow(at, 18 * open, Gold, .88f);
        Main.EntitySpriteDraw(bloom, center, null, new Color(19, 15, 35) * open,
            angle, bloom.Size() * .5f, new Vector2(8, 21 * open) / bloom.Size(), SpriteEffects.None);
        Star(at + up * 4 + axis * 3, 13 + 47 * fire, Color.LemonChiffon, .85f * open, angle);
    }

    internal static void Flight(Projectile arrow, bool carrier)
    {
        Vector2 axis = arrow.rotation.ToRotationVector2();
        Vector2 across = new(-axis.Y, axis.X);
        Vector2 at = arrow.Center;
        if (arrow.ai[2] == 1)
        {
            Streak(at - axis * 65, at + axis * 8, 16, Gold, .79f);
            Star(at + axis * 7, 26, Gold, .63f, arrow.rotation);
        }
        // Two updates per tick. The paired flight feathers tuck in over six ticks.
        float open = Math.Max(0, 1 - (100 - arrow.timeLeft) / 12f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = across * side;
            Vector2 root = at - axis * 8 + edge * 3;
            if (carrier)
                Quill(at - axis * 32 + edge * (10 + 10 * open), root, 16, Gold, .86f);
            else
                Streak(at - axis * 23 + edge * (6 + 4 * open), root, 9, Teal, .52f);
        }
        if (!carrier) return;

        // The eye in the original 32x12 sprite sits seven pixels forward of centre.
        Vector2 eye = at + axis * 7;
        Ring(eye, 27, Gold, .7f, .42f + .46f * open, arrow.rotation);
        Streak(at - axis * 14, eye + axis * 4, 12, Gold, .92f);
    }

    internal static void Bloom(Vector2 at, float radius, int left)
    {
        float fade = left / 22f;
        float spread = MathF.Sqrt(1 - fade);
        // The wave texture peaks at r=102 of 256. Follow the collision radius
        // throughout the sweep and keep both fans inside the moving rim.
        Ring(at, radius * (256f / 102), Gold, .1f + .24f * fade);
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 4; i++)
        {
            float angle = -.48f + (i - 1.5f) * (.18f + .38f * spread) + .32f * spread;
            Vector2 ray = new(side * MathF.Cos(angle), MathF.Sin(angle));
            Vector2 bend = new(-ray.Y * side, ray.X * side);
            Vector2 tip = at + ray * (radius * (.98f - .035f * i));
            Vector2 basePoint = at + (ray * .58f + bend * .12f) * radius;
            float width = Math.Min(radius * .46f, 19 - i * 2);
            Quill(basePoint, tip, width, Teal, .68f * fade);
            Vector2 barb = Vector2.Lerp(basePoint, tip, .68f);
            Streak(basePoint - bend * (.09f * radius), barb, width * .58f, Gold, .65f * fade);
        }
    }

    // A narrow ink edge keeps the silhouette readable against bright sky.
    private static void Quill(Vector2 tail, Vector2 tip, float width, Color color, float strength)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var texture)) return;
        Vector2 delta = tip - tail;
        Vector2 center = (tail + tip) * .5f - Main.screenPosition;
        float angle = delta.ToRotation();
        Vector2 origin = texture.Size() * .5f;
        Vector2 scale = new Vector2(delta.Length(), width) / texture.Size();
        Main.EntitySpriteDraw(texture, center, null, new Color(17, 29, 49) * (.8f * strength),
            angle, origin, scale * new Vector2(1, 1.8f), SpriteEffects.None);
        color.A = 0;
        Main.EntitySpriteDraw(texture, center, null, color * strength, angle, origin, scale, SpriteEffects.None);
    }
}
