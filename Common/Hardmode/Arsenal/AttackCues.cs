using System;
using Microsoft.Xna.Framework;
using Terraria;
using static FracturedRefrain.Common.Hardmode.WeaponLight;
using static FracturedRefrain.Common.Hardmode.WeaponTrace;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// Read the same clocks as the weapon AI. Never infer a remote player's aim from the mouse.
internal static class AttackCues
{
    internal static void Draw(Projectile p)
    {
        Vector2 at = p.Center;
        int left = p.timeLeft;
        float clock = Main.GlobalTimeWrappedHourly;
        switch (p.ModProjectile)
        {
            case TideGuard when left > 105 && p.ai[1] == 0:
                // The two lips of the shell close over the actual parry window.
                float window = (left - 105) / 15f;
                Vector2 normal = p.ai[0].ToRotationVector2();
                Vector2 edge = new(-normal.Y, normal.X);
                Ring(at, 38 + window * 60, Frost, .57f, .38f, p.ai[0] + MathHelper.PiOver2);
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector2 lip = at + edge * i * (13 + 22 * window);
                    Streak(lip - normal * 19, lip, 12, Surf, .7f);
                    Star(lip, 24, Frost, .7f);
                }
                break;
            case TidalWave when p.ai[0] >= 2:
                float rise = (48 - left) / 12f;
                if (rise is >= 0 and < 1)
                {
                    bool counter = p.ai[0] == 3;
                    Vector2 splash = at - p.velocity * (48 - left);
                    Ring(splash, (counter ? 196 : 110) * MathF.Sqrt(rise), Frost, .72f * (1-rise),
                        .44f, p.rotation + MathHelper.PiOver2);
                    if (counter) Star(splash, 135, Brass, .8f * (1-rise), p.rotation);
                }
                break;
            case ReelingHarpoon when p.ai[1] > 0 && (uint)p.owner < Main.maxPlayers:
                Vector2 start = Main.player[p.owner].MountedCenter;
                float tension = Math.Min(1, p.ai[1] / 6);
                Streak(start, at, 13, Brass, .54f * tension);
                Streak(at, start, 7, Surf, .31f);
                break;
            case Iceberg:
                FrostBreak(p);
                break;
            case GearBlade:
                Assemble(p);
                break;
            case HammerBlast:
                float shock = Math.Clamp((6 - left) / 6f, 0, 1);
                Ring(at, 44 + 170 * shock, Brass, .75f * (1 - shock));
                for (int k = 0; k < 6; k++)
                {
                    Vector2 ray = (k * MathHelper.Pi / 3 + p.identity).ToRotationVector2();
                    Streak(at + ray * (shock * 70), at + ray * (38 + 55 * shock), 12, Arc, .56f * (1-shock));
                }
                break;
            case PumpkinShade when left >= 45:
                float fuse = (65 - left) / 20f;
                Glow(at, 42 + 40 * fuse, Flame, .25f + .34f * fuse);
                Star(at - Vector2.UnitY * (14 + fuse * 9), 17 + fuse * 20, Brass, .7f, fuse);
                break;
            case Rivet when p.ai[0] >= 0:
                float recall = 1 - Math.Clamp((left - 45) / 25f, 0, 1);
                Star(at, 24 + 24 * recall, Brass, .41f + .22f * MathF.Sin(clock * 15), p.rotation);
                break;
            case MagneticPole:
                Glow(at, 60 + 8 * MathF.Cos(clock * 8), p.ai[0] == 0 ? Color.HotPink : Arc, .38f);
                break;
            case CornerLens:
                // Disperse the glint over three facets of the turning prism.
                for (int i = 0; i < 3; i++)
                {
                    float phase = p.rotation + i * MathHelper.TwoPi / 3;
                    Star(at + phase.ToRotationVector2() * 9, 28, i == 0 ? Brass : i == 1 ? Jade : Iris,
                        .28f + .25f * MathF.Cos(phase), phase);
                }
                break;
            case Sunbeam when p.ai[0] == 0 && left > 64:
                Vector2 origin = at - p.velocity * (70 - left);
                Streak(origin, at, 12, Brass, (left - 64) * .08f);
                Star(origin, 42, Frost, (left - 64) * .07f, p.rotation);
                break;
            case WatchingArrow when p.ai[0] > 0:
                // A short leading pupil, not a persistent marker through walls.
                Vector2 forward = p.velocity.SafeNormalize(Vector2.UnitX);
                Vector2 brow = new(-forward.Y, forward.X);
                for (int side = -1; side <= 1; side += 2)
                    Streak(at - forward * 10 + brow * side * 7, at + forward * 12, 6, Brass, .5f);
                break;
            case OrganPipe when left >= 57:
                float crescendo = Math.Clamp((80 - left) / 20f, 0, 1);
                Vector2 mouth = at + p.rotation.ToRotationVector2() * 15;
                Glow(mouth, 20 + 28 * crescendo, Iris, .42f * crescendo);
                Streak(mouth, mouth + p.rotation.ToRotationVector2() * (9 + 32 * crescendo),
                    8, Frost, .56f * crescendo);
                break;
            case IceSkater when left <= 50:
                float t = 1 - left / 50f;
                Star(at, 25, Frost, .48f, t * MathHelper.TwoPi);
                if (p.ai[2] == 0 && left < 11)
                    Ring(new Vector2(p.ai[0], p.ai[1]), 8 + left * 14, Frost, .43f * t);
                break;
            case WarMachine when p.ai[1] > 0 && p.scale >= 1:
                int beat = ((int)p.ai[0] + 26) % 27;
                if (beat is > 4 and < 20) break;
                int target = (int)p.ai[1] - 1;
                if ((uint)target >= Main.maxNPCs || !Main.npc[target].active) break;
                int face = Main.npc[target].Center.X < at.X ? -1 : 1;
                Vector2 gun = at + Vector2.UnitX * (face * 18 * p.scale);
                if (beat < 5) Star(gun, 58, Brass, (5 - beat) * .16f);
                else Glow(gun, 34, Arc, (beat - 19) * .08f);
                break;
            case AncientQueen when p.ai[1] > 0:
                int flight = ((int)p.ai[0] - 1 + p.minionPos * 11) % 78;
                if (flight >= 36)
                    Glow(at + Vector2.UnitY * 8, 36, Brass, .52f - flight % 10 * .045f);
                else if (flight % 18 < 7)
                    Ring(at - p.velocity * (1 + flight % 18), 28 + 6 * (flight % 18), Brass,
                        .55f - .075f * (flight % 18), .44f, p.velocity.ToRotation() + MathHelper.PiOver2);
                break;
        }
    }

    private static void FrostBreak(Projectile p)
    {
        int age = 40 - p.timeLeft;
        Vector2 basePoint = p.Bottom - new Vector2(0, 6);
        if (age < 15)
            Ring(basePoint, 40 + age * 7, Frost, (1 - age / 15f) * .67f, .32f);
        if (p.ai[0] != 1) return;
        // Each fork launches on an eight-tick boundary from this radial offset.
        int next = p.timeLeft - p.timeLeft % 8;
        if (next <= 0) return;
        Vector2 edge = p.Center + (next * 2.1f).ToRotationVector2() * 110;
        float charge = 1 - (p.timeLeft - next) / 8f;
        Streak(Vector2.Lerp(edge, p.Center, .34f), edge, 10, Iris, charge * .45f);
        Star(edge, 14 + 36 * charge, Frost, charge * .66f);
    }

    private static void Assemble(Projectile p)
    {
        Vector2 hub = new(p.ai[1], p.ai[2]);
        if (p.timeLeft is > 40 and <= 49)
        {
            float close = (50 - p.timeLeft) * .1f;
            Streak(p.Center, hub, 10, Arc, .5f * close);
            if (p.ai[0] == 0) Glow(hub, 86, Brass, .55f * close);
        }
        if (p.ai[0] != 0 || p.timeLeft > 40 || p.timeLeft <= 31) return;
        float age = (40 - p.timeLeft) / 9f;
        Star(hub, 108, Brass, .82f * (1 - age), p.rotation);
        Ring(hub, 32 + 94 * age, Arc, .6f * (1 - age));
    }

    // Draw once, from the positive pole. The discharge may wander inside the
    // 22-pixel collision strip, while its endpoints stay on the two sockets.
    internal static void Current(Vector2 from, Vector2 to, int left)
    {
        Vector2 axis = to - from;
        if (axis.LengthSquared() < 1) return;
        Vector2 normal = new Vector2(-axis.Y, axis.X).SafeNormalize(Vector2.UnitY);
        int pieces = Math.Clamp((int)(axis.Length() / 35), 3, 32);
        Vector2 prior = from;
        Beam(from, to, 19, Arc, .24f);
        for (int i = 1; i <= pieces; i++)
        {
            float u = (float)i / pieces;
            float jump = MathF.Sin(i * 15.78f + (left / 3) * 7.23f);
            Vector2 tip = i == pieces ? to : from + axis * u + normal * (7 * jump);
            Beam(prior, tip, 9, Color.Lerp(Color.HotPink, Frost, u), .7f);
            prior = tip;
        }
        float sweep = (30 - left % 30) / 30f;
        Streak(Vector2.Lerp(from, to, Math.Max(0, sweep - .23f)), from + axis * sweep, 13, Frost, .76f);
    }
}
