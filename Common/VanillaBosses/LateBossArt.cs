using System;
using Microsoft.Xna.Framework;
using Terraria;
using static FracturedRefrain.Common.VanillaBosses.BossSilk;

namespace FracturedRefrain.Common.VanillaBosses;

internal static class LateBossArt
{
    private static readonly Color Shade = new(22, 12, 32, 130);
    private static readonly Color Sun = new(255, 88, 24, 0);
    private static readonly Color Gold = new(255, 200, 70, 0);
    private static readonly Color Frost = new(76, 193, 255, 0);
    private static readonly Color Ice = new(195, 247, 255, 0);
    private static readonly Color Flame = new(255, 54, 83, 0);
    private static readonly Color Violet = new(208, 99, 255, 0);
    private static readonly Color Tide = new(38, 226, 192, 0);

    internal static bool TryDraw(BossShot shot)
    {
        switch (shot)
        {
            case TempleSwing fist:
                Swing(fist);
                break;
            case TempleQuake wave: // Includes the two ClapWave fronts.
                Quake(wave);
                break;
            case TempleColumn column:
                Column(column);
                break;
            case TempleSweep sweep:
                Sweep(sweep);
                break;
            case FrostSplit or HuntingFlame:
                Spell(shot);
                break;
            case CrossArc arc:
                Lightning(arc);
                break;
            case StarCross star:
                Crossing(star);
                break;
            case DeathrayCue cue:
                Deathray(cue);
                break;
            default:
                return false;
        }
        return true;
    }

    private static float Charge(BossShot shot) => Math.Min(1f, (float)shot.DrawAge / shot.DrawWarning);
    private static float Flash(BossShot shot) => Math.Max(0, 1 - (shot.DrawAge - shot.DrawWarning - 1) / 6f);

    // Sample the same curve as the projectile, including the fist's sideways swing.
    // A traveling glint shows direction while the whole route stays readable.
    private static void Path(BossShot shot, Color color, Color spark)
    {
        float t = Charge(shot);
        int steps = shot.DrawPreview;
        int stride = shot is TempleSwing ? 2 : 4;
        Vector2 a = shot.DrawPosition(0);
        for (int i = 0; i < steps; i += stride)
        {
            Vector2 b = shot.DrawPosition(Math.Min(i + stride, steps));
            Beam(a, b, 6, Shade * .55f);
            Streak(a, b, 3 + t, color * (.53f + .32f * t));
            a = b;
        }
        float tick = t * steps;
        int k = Math.Min(steps - 1, (int)tick);
        Vector2 head = Vector2.Lerp(shot.DrawPosition(k), shot.DrawPosition(k + 1), tick - k);
        Streak(shot.DrawPosition(Math.Max(0, k - 3)), head, 5, spark * .65f);
        Star(head, 14 + t * 7, spark * .69f);
    }

    private static void Swing(TempleSwing fist)
    {
        // Contact comes from the NPC. Anchor the fire to the actual fist even
        // when a position update arrives before the projectile launch packet.
        NPC part = fist.DrawPart;
        Vector2 hand = part.Center;
        Vector2 end = fist.DrawPosition(fist.DrawPreview);
        float t = Charge(fist);
        if (!fist.DrawLive)
        {
            Path(fist, Sun, Gold);
            Bloom(end, 66, Sun * (.12f + .22f * t));
            Star(end, 25 + 15 * t, Gold * .55f);
        }
        else
        {
            int tick = fist.DrawAge - fist.DrawWarning;
            Vector2 tail = fist.DrawPosition(Math.Max(0, tick - 3));
            Vector2 side = (hand - tail).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.PiOver2);
            for (int i = -1; i <= 1; i++)
                Streak(tail + side * i * 24, hand + side * i * 13, 14, Sun * .57f);
            float impact = Math.Max(0, 1 - (fist.DrawPreview - tick) / 4f);
            Star(hand, 84, Gold * impact * .78f);
        }
        Bloom(hand, part.width * 2.3f, Sun * (.28f + .24f * t));
    }

    private static void Quake(TempleQuake wave)
    {
        bool clap = wave is ClapWave;
        Vector2 p = wave.Projectile.Center;
        Vector2 forward = wave.DrawAim.SafeNormalize(Vector2.UnitX);
        if (!wave.DrawLive)
        {
            Path(wave, clap ? Sun : Gold, Gold);
            float gap = 12 + 30 * (1 - Charge(wave));
            Streak(p + forward * gap, p, 10, Sun * .7f);
            Bloom(p, 64, Sun * .21f);
            return;
        }
        float size = wave.DrawSize;
        Streak(p - forward * 68, p, size, Sun * .64f);
        // Floor shock throws up a comb of embers. Clapping hands throw
        // mirrored lips of fire above and below the traveling pressure wave.
        for (int j = 0; j < 4; j++)
        {
            float u = (wave.DrawAge * .079f + j * .25f) % 1;
            Vector2 foot = p - forward * (52 * u);
            Vector2 rise = Vector2.UnitY * (5 + 17 * MathF.Sin(MathHelper.Pi * u));
            Streak(foot - rise, foot, 7, Gold * (.77f * (1 - u)));
            if (clap)
                Streak(foot + rise, foot, 7, Sun * (.8f * (1 - u)));
        }
        Beam(p - forward * 10, p + forward * 10, size, Shade);
        Bloom(p, 58, Sun * .62f);
        Beam(p - Vector2.UnitY * 12, p + Vector2.UnitY * 12, 14, Gold * .9f);
        Star(p, 30 + 28 * Flash(wave), Gold * .86f, clap ? MathHelper.PiOver4 : 0);
    }

    private static void Spell(BossShot shot)
    {
        bool cold = shot is FrostSplit;
        Color trail = cold ? Frost : Flame;
        Color core = cold ? Ice : Gold;
        Vector2 p = shot.Projectile.Center;
        if (!shot.DrawLive)
        {
            Path(shot, trail, core);
            // The six frost shards share one origin. Keep their glints apart.
            float t = Charge(shot);
            Vector2 axis = (shot.DrawPosition(1) - p).SafeNormalize(Vector2.UnitY);
            Vector2 seed = p + axis * (32 - 23 * t);
            Streak(seed + axis * 14, seed, 7 + t * 4, trail * .75f);
            Star(seed, 17 + t * 9, core * (.42f + t * .24f), axis.ToRotation());
            return;
        }
        int tick = shot.DrawAge - shot.DrawWarning;
        Vector2 prior = shot.DrawPosition(tick - 1);
        Vector2 dir = (p - prior).SafeNormalize(Vector2.UnitY);
        Vector2 side = new(-dir.Y, dir.X);
        float size = shot.DrawSize;
        for (int i = Math.Min(tick, 6); i > 0; i--)
        {
            float strength = 1 - i / 7f;
            Beam(shot.DrawPosition(tick - i), shot.DrawPosition(tick - i + 1),
                size * strength, trail * (.55f * strength));
        }
        Bloom(p, size * 3.2f, trail * .44f);
        Beam(p - dir * size * .45f, p + dir * size * .45f, size * 1.2f, Shade);
        for (int i = -1; i <= 1; i += 2)
        {
            if (cold)
            {
                Vector2 facet = p + side * i * 6 - dir * 3;
                Streak(p - dir * 15, facet, 4, trail * .75f);
                Streak(facet, p + dir * 7, 5, core * .74f);
            }
            else
            {
                float sway = MathF.Sin(tick * .49f + i);
                Vector2 tongue = p - dir * (25 + sway * 8) + side * (i * 9 + sway * 6);
                Streak(tongue, p + side * i * 5, 10, trail * .84f);
            }
        }
        Streak(p - dir * size, p + dir * size * .46f, size * .78f, core * .88f);
        Star(p, size * (1.6f + Flash(shot)), core * .86f, dir.ToRotation());
    }

    private static void Guide(Vector2 a, Vector2 b, float width, Color tint, float t)
    {
        Beam(a, b, width + 4, Shade * .65f);
        Beam(a, b, width, tint * (.51f + .24f * t));
        Streak(Vector2.Lerp(a, b, Math.Max(0, t - .29f)), Vector2.Lerp(a, b, t),
            width + 2, tint * .48f);
    }

    private static void FireBeam(WarningBeam beam, Color tint, Color core)
    {
        Vector2 start = beam.DrawStart;
        Vector2 tip = beam.DrawTip;
        float width = beam.DrawWidth;
        bool paired = beam is CrossArc or StarCross;
        Beam(start, tip, width + 6, Shade);
        Beam(start, tip, width, tint * (paired ? .67f : .78f));
        if (paired)
        {
            // The paired discharges overlap at the target. Keep most of the
            // crossing blue or violet, reserving white for a traveling spark.
            Beam(start, tip, width * .24f, core * (.37f + .07f * Flash(beam)));
            float t = ((beam.DrawAge - beam.DrawWarning - 1) % 8 + 1) / 8f;
            Vector2 spark = Vector2.Lerp(start, tip, t);
            Streak(Vector2.Lerp(start, tip, Math.Max(0, t - .09f)), spark, 4, core * .63f);
            Star(spark, 23, core * .79f, (tip - start).ToRotation());
        }
        else
            Beam(start, tip, width * .36f, core * (.68f + .23f * Flash(beam)));
        Star(start, 48 + 45 * Flash(beam), core * .85f);
    }

    private static void Column(TempleColumn beam)
    {
        Vector2 a = beam.DrawStart;
        Vector2 b = beam.DrawEnd(0);
        float t = Charge(beam);
        Vector2 edge = Vector2.UnitX * (beam.DrawWidth * .5f);
        if (beam.DrawLive)
            FireBeam(beam, Sun, Gold);
        else
        {
            // Keep both edges of the wide column visible, even high above the floor.
            Beam(a, b, beam.DrawWidth, Sun * .09f);
            Guide(a - edge, b - edge, 3, Sun, t);
            Guide(a + edge, b + edge, 3, Sun, t);
            Streak(a, Vector2.Lerp(a, b, t), 6, Gold * .57f);
        }
        Bloom(a, 104, Sun * (.25f + .36f * t));
        for (int j = 0; j < 12; j++)
        {
            float u = (j / 12f + beam.DrawAge * (beam.DrawLive ? .032f : .009f)) % 1;
            Vector2 side = edge * (j % 2 == 0 ? 1 : -1);
            Vector2 foot = Vector2.Lerp(a, b, Math.Max(0, u - .09f)) + side;
            Vector2 ember = Vector2.Lerp(a, b, u) + side * (.74f + .2f * MathF.Sin(j + 24 * u));
            Streak(foot, ember, beam.DrawLive ? 9 : 5, Gold * (.36f + .28f * t));
        }
    }

    private static void Lightning(CrossArc arc)
    {
        Vector2 a = arc.DrawStart;
        Vector2 b = arc.DrawEnd(0);
        float t = Charge(arc);
        if (arc.DrawLive)
            FireBeam(arc, Frost, Ice);
        else
            Guide(a, b, 3, Frost, t);
        Bloom(a, 94, Violet * (.22f + .27f * t));
        Star(a, 28 + 27 * t, Ice * .82f, arc.DrawAge * .063f);
        // Keep the jagged discharge inside the straight collision corridor.
        Vector2 side = (b - a).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.PiOver2);
        Vector2 previous = a;
        for (int i = 1; i <= 36; i++)
        {
            float offset = MathF.Sin(i * 2.34f + (arc.DrawAge / 3) * 3.7f);
            Vector2 p = i == 36 ? b : Vector2.Lerp(a, b, i / 36f) + side * (offset * arc.DrawWidth * .36f);
            Streak(previous, p, arc.DrawLive ? 3 : 2, Ice * .32f);
            previous = p;
        }
    }

    private static void Crossing(StarCross star)
    {
        Vector2 focus = star.DrawOrigin;
        if (star.DrawLive)
        {
            FireBeam(star, Violet, Ice);
            Star(focus, 62 + 40 * Flash(star), Gold * .55f);
            return;
        }
        float t = Charge(star);
        Guide(star.DrawStart, focus, 3, Violet, t);
        Guide(star.DrawEnd(1), focus, 3, Violet, t);
        // Preserve the paired gold stars' original orbit and distance from the crossing.
        float turn = .04f * star.Projectile.ai[2];
        float angle = (star.DrawAge - star.DrawWarning) * turn;
        Vector2 radius = star.DrawAim * .35f;
        Vector2 p = focus + radius.RotatedBy(angle);
        Streak(focus + radius.RotatedBy(angle - turn * 6), p, 9, Violet * .7f);
        Bloom(p, 82, Gold * .43f);
        Star(p, 47 + 22 * t, Gold, angle);
        Star(focus, 18 + 20 * t, Ice * .46f, star.DrawAim.ToRotation());
    }

    private static void Sweep(TempleSweep sweep)
    {
        Vector2 a = sweep.DrawStart;
        if (sweep.DrawLive)
        {
            FireBeam(sweep, Sun, Gold);
            float flow = ((sweep.DrawAge - sweep.DrawWarning) % 8) / 8f;
            Streak(a, Vector2.Lerp(a, sweep.DrawTip, flow), 8, Gold * .47f);
            return;
        }
        float t = Charge(sweep);
        Vector2 first = sweep.DrawEnd(0);
        Vector2 last = sweep.DrawEnd(1);
        Guide(a, first, 5, Gold, t);
        Guide(a, sweep.DrawEnd(.5f), 2, Sun, t);
        Guide(a, last, 3, Sun, t);
        float span = MathHelper.WrapAngle((last - a).ToRotation() - (first - a).ToRotation());
        Fan(a, first - a, span, t, Sun, Gold);
        Bloom(a, 98, Sun * (.19f + .37f * t));
        Star(a, 25 + 28 * t, Gold * .82f);
    }

    private static void Deathray(DeathrayCue cue)
    {
        // Vanilla chooses again at frame 180. Keep the forecast attached to
        // the eye and nearest player. Never draw a second active deathray.
        NPC eye = cue.DrawPart;
        Vector2 start = eye.Center;
        int target = Player.FindClosest(start, 1, 1);
        if ((uint)target >= Main.maxPlayers)
            return;
        Vector2 aim = (Main.player[target].Center - start).SafeNormalize(-Vector2.UnitY) * 2300;
        float angle = MathHelper.Pi / 3 * (aim.X < 0 ? -1 : 1);
        Vector2 opening = aim.RotatedBy(angle);
        float t = Charge(cue);
        Guide(start, start + opening, 6, Tide, t);
        Guide(start, start + aim.RotatedBy(-angle), 2.5f, Frost, t);
        Fan(start, opening, -2 * angle, t, Tide, Ice);
        float crest = t * t * t;
        Bloom(start, 135 - 55 * t, Tide * (.22f + .31f * t));
        Star(start, 28 + 45 * crest, Ice * (.4f + .46f * crest), opening.ToRotation());
        Streak(start, start + opening * (.042f + .06f * crest), 10, Ice * (.52f + .35f * crest));
    }

    // Trace the angular motion at several distances. No opaque wedge, and no
    // interpolation across the chord that would pull the glints inside the arc.
    private static void Fan(Vector2 start, Vector2 opening, float span, float t, Color trail, Color head)
    {
        Vector2 ray = opening.RotatedBy(span * t);
        for (int band = 0; band < 3; band++)
        {
            float r = band == 0 ? .1f : band == 1 ? .27f : .57f;
            Vector2 front = start + ray * r;
            Vector2 p = front;
            for (int j = 1; j <= 6; j++)
            {
                float progress = Math.Max(0, t - .037f * j);
                Vector2 prev = start + opening.RotatedBy(span * progress) * r;
                Beam(prev, p, 9 - j, trail * (.55f - .075f * j));
                if (progress <= 0)
                    break;
                p = prev;
            }
            Bloom(front, 52, trail * .36f);
            Star(front, band == 0 ? 31 : 23, head * .82f, ray.ToRotation());
        }
    }
}
