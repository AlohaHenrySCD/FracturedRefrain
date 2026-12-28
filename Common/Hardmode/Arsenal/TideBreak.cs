using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using static FracturedRefrain.Common.Hardmode.WeaponLight;
using static FracturedRefrain.Common.Hardmode.WeaponTrace;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// Called only by the client draw hooks. Update decrements timeLeft after AI and collision.
internal static class TideBreak
{
    private const int Closed = CoastRules.GuardCooldown - CoastRules.GuardWindow;
    private const int Runoff = 6;
    internal static bool Draining(Projectile p) => Closed - p.timeLeft is > 0 and <= Runoff;

    private static Vector2 Up(Vector2 aim) => new Vector2(aim.Y, -aim.X) * (aim.X < 0 ? -1 : 1);

    private static Vector2 Blade(Vector2 at, Vector2 aim, bool visible)
    {
        Vector2 edge = aim * .6f + Up(aim) * .8f;
        if (visible && ModVfxAssets.TryGet(TidalWave.BladeTexture, out var blade))
            Main.EntitySpriteDraw(blade, at - edge * 30 - Main.screenPosition, null, Color.White,
                edge.ToRotation() + MathHelper.PiOver4, new Vector2(0, blade.Height), 52f / blade.Width, 0);
        return edge;
    }

    internal static void Guard(Projectile p)
    {
        Vector2 at = p.Center;
        Vector2 aim = p.ai[0].ToRotationVector2();
        Vector2 edge = Blade(at, aim, !p.hide);
        Vector2 across = new(-edge.Y, edge.X);
        if (p.hide)
        {
            if (!Draining(p)) return;
            float fall = (Closed - p.timeLeft) / (float)Runoff;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 lip = at + across * (side * 9) - edge * (12 * fall);
                Vector2 drop = Vector2.UnitY * ((28 + side * 6) * fall * fall);
                Streak(lip + edge * 16 + drop * .55f, lip + drop, 10, Surf, .55f - .48f * fall);
            }
            return;
        }

        float age = CoastRules.GuardCooldown - 1 - p.timeLeft;
        float close = age / (CoastRules.GuardWindow - 1);
        Vector2 wash = at - aim * 9 + Vector2.UnitY * (8 * close);
        Streak(wash + edge * 44, wash - edge * 30, 34, Surf, .22f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 lip = across * side;
            Vector2 root = at + edge * 39 + lip * 5;
            Vector2 bend = at + edge * 6 + lip * (52 - 36 * close);
            Vector2 tip = at - edge * (20 - 13 * close) + lip * 6;
            Curl(root, bend, tip, 15, .85f);
            float flow = (age * .085f + (side > 0 ? .5f : 0)) % 1;
            Streak(Point(root, bend, tip, Math.Max(0, flow - .38f)), Point(root, bend, tip, flow),
                11, Frost, .78f * MathF.Sin(flow * MathHelper.Pi));
        }
    }

    internal static void Undertow(Projectile p)
    {
        if (p.timeLeft == 48) return;
        Vector2 aim = p.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 up = Up(aim);
        bool back = p.ai[0] == 4;
        bool perfect = p.ai[2] < 0;
        float beat = MathF.Sin((48 - p.timeLeft) * .41f);
        Vector2 lip = p.Center + aim * (p.width * .38f);
        // Opposite edges peel from the two light swings. Both roll back in on the heavy.
        for (int side = -1; side <= 1; side += 2)
        {
            if (p.ai[0] == 0 && side < 0 || p.ai[0] == 1 && side > 0) continue;
            Vector2 fin = up * side;
            Vector2 bend = p.Center + fin * (p.width * .72f + beat * 4);
            Vector2 tail = p.Center - aim * (back ? 53 : 34) + fin * (back ? 5 : 19);
            Curl(tail, bend, lip, back ? 17 : 12, back ? .78f : .58f);
            Vector2 pearl = Point(tail, bend, lip, .53f + beat * .27f);
            Streak(pearl - aim * 19, pearl, 9, perfect ? Brass : Frost, .74f);
        }
        if (!back) return;
        // The brightest glint lasts only through the first six frames of the return.
        float pulse = Math.Clamp((p.timeLeft - 17) / 6f, 0, 1);
        Star(lip, (perfect ? 60 : 32) + 26 * pulse, perfect ? Brass : Frost,
            .33f + pulse * .53f, aim.ToRotation() + beat * .24f);
    }

    internal static void Recoil(Projectile p)
    {
        // A newly spawned shot can be drawn before its first update. Only the three
        // completed stationary updates (47, 46, 45) press the surface inward.
        if (p.timeLeft is < 45 or > 47) return;
        float press = (47 - p.timeLeft) * .5f;
        Vector2 aim = p.ai[1].ToRotationVector2();
        Vector2 up = Up(aim);
        Vector2 at = p.Center + aim * (38 - 13 * press);
        Vector2 edge = Blade(at, aim, true);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 rim = p.Center + aim * 46 + up * (side * (38 + 7 * press));
            Curl(rim, at + up * (side * 24), at, 22, .9f);
        }
        Vector2 glint = at + edge * 10;
        Streak(glint - edge * 29, glint + edge * 8, 16, Brass, .86f);
        Star(glint, 84 - 29 * press, Brass, .94f, edge.ToRotation());
    }

    internal static void Breach(Projectile p)
    {
        Vector2 aim = p.ai[1].ToRotationVector2();
        Vector2 up = Up(aim);
        Vector2 at = p.Center;
        int ticks = 45 - p.timeLeft;
        float rise = Math.Min(1, ticks / 5f);
        float roll = MathF.Sin(ticks * .34f);
        // The nose stays on the moving wave. Only the back and wake unroll behind it.
        Vector2 nose = at + aim * (p.width * .48f);
        Vector2 root = at - aim * (33 + 49 * rise) - up * (6 + 9 * roll);
        Vector2 arch = at + up * (65 + 17 * rise + 4 * roll);
        Curl(root, arch, nose, 27, .95f);
        Curl(root, at - up * 48, nose, 16, .52f);
        Streak(root - aim * 34 + Vector2.UnitY * (9 * rise), at, 48, Surf, .23f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 fin = root - aim * (7 + 25 * rise) + up * (side * (10 + 18 * rise) - 5 * roll);
            Curl(fin, root - aim * 5, root + aim * 17, 17, .52f * rise);
            Vector2 crest = at + aim * 26 + up * (side * 31);
            Streak(crest - aim * 49 + up * (side * (16 + 7 * roll)), crest, 13, Frost, .53f);
        }
    }

    private static Vector2 Point(Vector2 a, Vector2 b, Vector2 c, float t) =>
        Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t);

    // A narrow slice of the meteor's soft spine joins without repeating its bright head.
    // The wider ink underlay keeps each crest readable on a bright sea.
    private static void Curl(Vector2 a, Vector2 b, Vector2 c, float width, float strength)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var streak)) return;
        Rectangle strip = new(164, 0, 8, streak.Height);
        Vector2 origin = strip.Size() * .5f;
        Vector2 prev = a;
        int steps = Vector2.DistanceSquared(a, c) > 90 * 90 ? 8 : 5;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 next = Point(a, b, c, t);
            Vector2 delta = next - prev;
            Vector2 pos = (prev + next) * .5f - Main.screenPosition;
            Vector2 scale = new((delta.Length() + 1) / strip.Width, width * (.45f + .55f * t) / strip.Height);
            float angle = delta.ToRotation();
            float power = strength * (.34f + .66f * t);
            Main.EntitySpriteDraw(streak, pos, strip, new Color(4, 24, 56, 225) * power,
                angle, origin, scale * new Vector2(1, 2.2f), SpriteEffects.None);
            Color foam = Color.Lerp(Surf, Frost, t);
            foam.A = 0;
            Main.EntitySpriteDraw(streak, pos, strip, foam * power, angle, origin, scale, SpriteEffects.None);
            prev = next;
        }
    }
}
