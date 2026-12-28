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
            // Keep the normal third slash's splash separate from the counterattack.
            case TidalWave wave when p.ai[0] == 2 && p.ai[2] <= 0:
                float rise = (48 - left) / 12f;
                if (rise is > 0 and < 1)
                {
                    Vector2 splash = wave.LaunchPoint;
                    Ring(splash, 110 * MathF.Sqrt(rise), Frost, .72f * (1-rise),
                        .44f, p.rotation + MathHelper.PiOver2);
                }
                break;
            case ReelingHarpoon harpoon when p.ai[0] >= 0 && (uint)p.owner < Main.maxPlayers:
                Vector2 start = Main.player[p.owner].MountedCenter;
                Vector2 eye = harpoon.ChainEye;
                Streak(start, eye, 13, Brass, .54f);
                Streak(eye, start, 7, Surf, .31f);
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
            case Rivet when p.ai[0] >= 0:
                float recall = 1 - Math.Clamp((left - 90) / 30f, 0, 1);
                Star(at, 24 + 24 * recall, Brass, .41f + .22f * MathF.Sin(clock * 15), p.rotation);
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
            case OrganPipe when left >= 57:
                float crescendo = Math.Clamp((80 - left) / 20f, 0, 1);
                Vector2 mouth = at + p.rotation.ToRotationVector2() * 15;
                Glow(mouth, 20 + 28 * crescendo, Iris, .42f * crescendo);
                Streak(mouth, mouth + p.rotation.ToRotationVector2() * (9 + 32 * crescendo),
                    8, Frost, .56f * crescendo);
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
        int age = 26 - p.timeLeft;
        Vector2 basePoint = p.Bottom - new Vector2(0, 6);
        if (age < 15)
            Ring(basePoint, 40 + age * 7, Frost, (1 - age / 15f) * .67f, .32f);
        float charge = 1 - p.timeLeft / 26f;
        Star(p.Top, 14 + 36 * charge, Frost, charge * .66f);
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
        if (p.ai[0] >= 0) return;
        float age = ((p.ai[0] == -2 ? 16 : 40) - p.timeLeft) / 9f;
        if (age is < 0 or >= 1) return;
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
