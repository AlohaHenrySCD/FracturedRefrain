using System;
using Microsoft.Xna.Framework;
using Terraria;
using static FracturedRefrain.Common.VanillaBosses.BossSilk;

namespace FracturedRefrain.Common.VanillaBosses;

internal static class EarlyBossArt
{
    private static readonly Color Ember = new(255, 72, 42, 0);
    private static readonly Color Amber = new(255, 167, 52, 0);
    internal static readonly Color Arc = new(62, 205, 255, 0);
    private static readonly Color Petal = new(255, 92, 151, 0);
    private static readonly Color Pollen = new(118, 255, 175, 0);
    private static readonly Color Thorn = new(205, 239, 63, 0);
    private static readonly Color Core = new(255, 243, 194, 0);

    internal static bool TryDraw(BossShot shot)
    {
        switch (shot)
        {
            case WallSweep wall:
                if (wall.DrawLive)
                    Discharge(wall, wall.DrawStart, wall.DrawTip, WallSweep.Width, Ember);
                else
                {
                    Fan(wall, wall.DrawStart, wall.DrawEnd(0), wall.DrawEnd(.5f), wall.DrawEnd(1), Ember);
                    Gather(wall, wall.DrawFocus, Amber);
                }
                break;
            case SegmentLaser or ProbeSweep:
                var beam = (WarningBeam)shot;
                if (beam.DrawLive)
                    Discharge(beam, beam.DrawStart, beam.DrawTip, beam.DrawWidth, Arc);
                else
                {
                    if (beam is ProbeSweep)
                        Fan(beam, beam.DrawStart, beam.DrawEnd(0), beam.DrawEnd(.5f), beam.DrawEnd(1), Arc);
                    else
                        Guide(beam, beam.DrawStart, beam.DrawEnd(.5f), 4, Arc);
                    Gather(beam, beam.DrawStart, Arc);
                }
                break;
            case DrillRush or PlanteraBite:
                Rush((RushPath)shot, shot is DrillRush ? Arc : Petal);
                break;
            case WallVolley or SlagWave or PetalShot or ThornBall or SpiralSpore:
                Flight(shot, shot switch {
                    WallVolley => Ember, SlagWave => Amber, PetalShot => Petal, ThornBall => Thorn, _ => Pollen
                });
                break;
            default:
                return false;
        }
        return true;
    }

    private static void Guide(BossShot shot, Vector2 start, Vector2 end, float width, Color color)
    {
        float charge = (float)shot.DrawAge / shot.DrawWarning;
        color.A = 143;
        Beam(start, end, width, color * (.6f + .23f * charge));
        Vector2 head = Vector2.Lerp(start, end, charge);
        Streak(Vector2.Lerp(start, head, .64f), head, width * .68f, Core * .58f);
    }

    private static void Fan(BossShot shot, Vector2 start, Vector2 first, Vector2 mid, Vector2 last, Color color)
    {
        Guide(shot, start, first, 3.5f, color);
        Guide(shot, start, mid, 2.5f, Color.Lerp(color, Core, .4f));
        Guide(shot, start, last, 2, color);
    }

    private static void Gather(BossShot shot, Vector2 center, Color color)
    {
        float t = (float)shot.DrawAge / shot.DrawWarning;
        Bloom(center, 86 - 42 * t, color * (.26f + .25f * t));
        Star(center, 26 + 35 * t * t, color * .96f, .7f * t);
        for (int i = 0; i < 3; i++)
        {
            Vector2 axis = (i * 2.2f + t * .9f).ToRotationVector2();
            Streak(center + axis * (58 - 40 * t), center + axis * (36 - 31 * t), 4, color * .72f);
        }
    }

    private static void Discharge(BossShot shot, Vector2 start, Vector2 end, float width, Color color)
    {
        int tick = shot.DrawAge - shot.DrawWarning;
        bool electric = shot is WarningBeam;
        Vector2 normal = (end - start).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.PiOver2);
        // Solid colour under the additive filaments preserves contrast against lava and bright skies.
        Beam(start, end, width, electric ? new Color(33, 142, 229, 224) : new Color(240, 52, 25, 224));
        Beam(start, end, width * .32f, (electric ? Pollen : Core) * .69f);
        Vector2 previous = start;
        for (int i = 1; i <= 22; i++)
        {
            float phase = electric ? i * 9.73f + (tick / 2) * 5.3f : i * 1.3f - tick * .38f;
            float offset = i == 22 ? 0 : MathF.Sin(phase) * width * .28f;
            Vector2 next = Vector2.Lerp(start, end, i / 22f) + normal * offset;
            if (electric)
                Beam(previous, next, 2.4f, Core * .57f);
            else
                Streak(previous, next, 4, Amber * .76f);
            previous = next;
        }
        Star(start, 60 + 10 * Math.Max(0, 5 - tick), color * .9f, tick * .07f);
    }

    private static void Rush(RushPath path, Color color)
    {
        Vector2 start = path.DrawOrigin;
        if (!path.DrawLive)
        {
            Vector2 end = path.DrawPosition(path.DrawPreview);
            Guide(path, start, end, 5, color);
            Gather(path, start, color);
            Star(end, 38, color, path.DrawAim.ToRotation());
            return;
        }
        // NPC contact is the only hitbox. Follow its received position during a rush.
        Vector2 head = path.DrawSource.Center;
        Vector2 axis = path.DrawAim.SafeNormalize(Vector2.UnitY);
        Vector2 side = new(-axis.Y, axis.X);
        float length = Math.Min(Vector2.Distance(start, head), 104);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 point = head + side * (i * 17);
            Streak(point - axis * length, point, i == 0 ? 11 : 5, color * .58f);
        }
        Star(head, 65, color, axis.ToRotation());
    }

    private static void Flight(BossShot shot, Color color)
    {
        int tick = shot.DrawAge - shot.DrawWarning;
        if (!shot.DrawLive)
        {
            // Keep every original preview sample on its own moving or curved path.
            Color guide = color;
            guide.A = 172;
            for (int i = 0; i < shot.DrawPreview; i += 4)
            {
                Vector2 a = shot.DrawPosition(i), b = shot.DrawPosition(i + 2);
                Beam(a, b, 3, guide * .8f);
                float phase = (shot.DrawAge - i + shot.DrawPreview) % shot.DrawPreview;
                Streak(a, b, 3.5f, Core * (.6f * (1 - phase / shot.DrawPreview)));
            }
            // The fourteen spore warnings and the fan volleys share one origin.
            // Offset each bud along its spoke to keep the two gaps open.
            Vector2 bud = shot.DrawPosition(2);
            float charge = (float)shot.DrawAge / shot.DrawWarning;
            Star(bud, 20 + 14 * charge, color * .74f, shot.DrawAim.ToRotation());
            return;
        }

        Vector2 head = shot.Projectile.Center;
        Vector2 axis = (head - shot.DrawPosition(tick - 1)).SafeNormalize(Vector2.UnitY);
        Vector2 normal = new(-axis.Y, axis.X);
        int size = shot.DrawSize;
        float flutter = MathF.Sin(.26f * tick + shot.Projectile.ai[2] * 2);
        Vector2 tail = shot.DrawPosition(Math.Max(0, tick - 5));
        Bloom(head - axis * 4, size * 3.5f, color * .24f);
        Streak(tail, head, size * .68f, color * .72f);
        if (shot is ThornBall)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 barb = (i * MathHelper.TwoPi / 5 + tick * .17f).ToRotationVector2();
                Streak(head + barb * 15, head + barb * 5, 6, Thorn);
            }
        }
        else if (shot is PetalShot or SpiralSpore)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 petal = normal * (i * (6 + 3 * flutter));
                Streak(head - axis * 18 + petal * 2, head + petal * .6f, 5, color * .92f);
                Bloom(tail + petal, 13, color * .74f);
            }
        }
        else
        {
            // Slag sheds embers upwards while eye bolts stream along their own axes.
            Vector2 drift = shot is SlagWave ? -Vector2.UnitY * (12 + flutter * 5) : normal * (5 * flutter);
            Streak(tail + drift, head - axis * 5, 5, Amber * .76f);
            Bloom(tail + drift, 16, Ember * .72f);
        }
        Color body = color;
        body.A = 242;
        Bloom(head, size * 3.1f, body);
        Star(head, size * 1.9f, Core * .92f, axis.ToRotation() + flutter * .24f);
    }
}
