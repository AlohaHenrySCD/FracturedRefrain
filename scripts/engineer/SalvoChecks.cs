using System;
using System.Linq;
using System.Numerics;
using FracturedRefrain.Common.Hardmode.Engineer;

internal static class SalvoChecks
{
    internal static void Run(Action<bool, string> check)
    {
        check(FoundrySalvo.RailGap * 2 == 140 && FoundrySalvo.RailReach == 1280 &&
            FoundrySalvo.CrossHub == 96 && FoundrySalvo.CrossReach == 1020, "Preserve rail gap and furnace hub");
        check(FoundrySalvo.Warning == 22 && FoundrySalvo.Period == 108 &&
            FoundrySalvo.PrismLock + FoundrySalvo.Warning == 98, "Charge and prism timing");

        foreach (var (phase, pairs, fire) in new[]
        {
            (1, 4, new[] { 23, 55 }), (2, 6, new[] { 23, 62 }), (3, 5, new[] { 23, 47, 71 })
        })
        {
            check(FoundrySalvo.Pairs(phase) == pairs, "Lane count");
            for (int port = 0; port < 3; port++)
            {
                var vents = Enumerable.Range(0, 216).Where(t => FoundrySalvo.VentAge(phase, t, port) == 0);
                check(vents.SequenceEqual(port < phase ? new[] { 1 + port * 5 } : Array.Empty<int>()),
                    "Each unlocked exhaust pair opens once per phase, never on a repeating salvo");
            }
            var locks = Enumerable.Range(1, 108).Where(t => FoundrySalvo.Beat(phase, t) != 0).ToArray();
            check(locks.Select(t => t + FoundrySalvo.Warning).SequenceEqual(fire), "Recoil aligns with first live frame");
            for (int i = 0; i < locks.Length; ++i)
            {
                int beat = FoundrySalvo.Beat(phase, locks[i]);
                check(beat == i + 1 && FoundrySalvo.Beat(phase, locks[i] + 108) == beat, "Stable beat order");
                var left = FoundrySalvo.Lane(phase, beat, -1, 0);
                var right = FoundrySalvo.Lane(phase, beat, 1, 0);
                for (int age = 23; age <= FoundrySalvo.Duration; ++age)
                {
                    var a = FoundrySalvo.Path(left.round, age);
                    var b = FoundrySalvo.Path(right.round, age);
                    float gap = right.offset + b.bend - left.offset - a.bend;
                    // Allow for the 12x12 projectile and a 20x42 standing player,
                    // even at the closest radius and with a diagonal orientation.
                    check(2 * Math.Min(a.radius, b.radius) * MathF.Sin(gap / 2) > 64,
                        "Wide passable opening between the two innermost rounds");
                    for (int pair = 1; pair < pairs; pair++)
                    {
                        var l = FoundrySalvo.Lane(phase, beat, -1, pair);
                        var r = FoundrySalvo.Lane(phase, beat, 1, pair);
                        float dl = left.offset + a.bend - l.offset - FoundrySalvo.Path(l.round, age).bend;
                        float dr = r.offset + FoundrySalvo.Path(r.round, age).bend - right.offset - b.bend;
                        check(dl > 0 && dr > 0 && dl + dr + gap < MathF.Tau, "Outer rounds never fold into the gap");
                    }
                }
            }

            // 145 ticks of live + warning shots, both prisms, and room for
            // concurrent net, hammer, fence, rail and cross, without slot drops.
            int[] counts = new int[108 * 10];
            for (int tick = 1; tick < counts.Length; ++tick)
            {
                int count = FoundrySalvo.Beat(phase, tick) > 0 ? pairs * 2 : 0;
                if (phase > 1 && tick % 108 == FoundrySalvo.PrismLock) count += 6;
                for (int t = tick; t < Math.Min(counts.Length, tick + FoundrySalvo.Duration); ++t)
                    counts[t] += count;
            }
            check(counts.Max() + 5 < EngineerCycle.MaxShots, "Worst-case projectile budget");
            Console.WriteLine($"Phase {phase} peak including cold rounds and prisms: {counts.Max()}");
        }

        foreach (Round round in Enum.GetValues<Round>())
        {
            const float aim = -2.41f;
            var velocity = new Vector2(MathF.Cos(aim), MathF.Sin(aim)) * (int)round;
            check(FoundrySalvo.FromSpeed(velocity.Length()) == round, "Recover shot from synced launch speed");
            Vector2 At(int age)
            {
                var (radius, bend) = FoundrySalvo.Path(round, age);
                return new Vector2(MathF.Cos(aim + bend), MathF.Sin(aim + bend)) * radius;
            }
            // Emulate a world-position correction during flight. Remaining
            // samples must stay on the advertised curve at far-world coordinates.
            Vector2 origin = new(126040, 32088);
            foreach (int join in new[] { 0, 22, 30, 57, 99 })
            {
                Vector2 point = origin + At(join);
                for (int age = join + 1; age <= FoundrySalvo.Duration; ++age)
                {
                    Vector2 step = At(age) - At(age - 1);
                    point += step;
                    check(step.Length() is > 0 and < 18 && Vector2.Distance(point, origin + At(age)) < .5f,
                        "Smooth motion follows sights after resync");
                }
            }
        }
        check(FoundrySalvo.Path(Round.Steel, 22) == (96f, 0f) &&
            FoundrySalvo.Path(Round.Steel, 32) == (182.4f, 0f), "Steel accelerates after the cold feed");
        check(FoundrySalvo.Path(Round.Prism, 32) == (228f, 0f) &&
            FoundrySalvo.Path(Round.SlagCW, 67) == (528f, .60f) &&
            FoundrySalvo.Path(Round.SlagCCW, 67) == (582f, -.60f), "Prism and embers at 120% flight speed");
        check(FoundrySalvo.Path(Round.ForgeLeft, 48).bend < .28f &&
            FoundrySalvo.Path(Round.ForgeRight, 49).bend == -.28f, "Forge closes in 27 live ticks");
        check(FoundrySalvo.Path(Round.SlagCW, 60).bend > .4f && FoundrySalvo.Path(Round.SlagCCW, 60).bend < -.4f,
            "Alternating ember curl");
        check(FoundrySalvo.Path(Round.ForgeLeft, 54).bend == .28f && FoundrySalvo.Path(Round.ForgeRight, 54).bend == -.28f,
            "Forge banks close then straighten");
    }
}
