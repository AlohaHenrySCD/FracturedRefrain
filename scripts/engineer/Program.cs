using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Hardmode.Engineer;

static void Check(bool pass, string reason)
{
    if (!pass) throw new InvalidOperationException(reason);
}

static void CheckSheet(string name, int width, int height, int frames = 1)
{
    byte[] png = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Engineer", name + ".png"));
    Check(png.Length >= 24 && BinaryPrimitives.ReadUInt64BigEndian(png) == 0x89504e470d0a1a0aUL &&
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == width &&
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == height * frames,
        $"{name}.png must have {frames} vertical frame(s) of {width}x{height}");
}

CheckSheet("ChiefEngineer", 288, 240, 2);
CheckSheet("Breastplate", 288, 240, 2);
CheckSheet("Visor", 288, 240);
CheckSheet("FurnaceSeams", 288, 240);
CheckSheet("RailArm", 136, 136);
CheckSheet("HammerArm", 136, 136);
CheckSheet("Flywheel", 206, 206);
CheckSheet("ArmLink", 104, 44);

foreach (var (warning, duration) in new[] { (72, 102), (54, 120), (30, 84), (60, 114) })
{
    HaloTiming At(int age) => new(age, warning, duration);
    Check(!At(0).Visible && At(1).Visible && At(duration).Visible && !At(duration + 1).Visible, "Halo lifetime");
    Check(At(warning).Charge == 1 && At(warning).Flight == 0 && At(warning + 1).Flight == 1, "Halo release");
}
Check(new HaloTiming(31, 30, 84).FanBurst == 0 && new HaloTiming(43, 30, 84).FanBurst == 1, "Rivet dispersion");
Check(new HaloTiming(54, 54, 120).HammerFall(66) == 0 && new HaloTiming(66, 54, 120).HammerFall(66) == 1 &&
    new HaloTiming(66, 54, 120).Shock(66) == 0 && new HaloTiming(84, 54, 120).Shock(66) == 1, "Hammer impact");

// NPC.ai stores the packed clock in a float. Resume from its wire value each frame.
static EngineerCycle Step(EngineerCycle state, int life, int broken = 0)
{
    EngineerCycle next = state.Next(life, 100, broken);
    EngineerCycle restored = EngineerCycle.Decode((int)(float)next.Packed);
    Check(restored == next, $"Clock lost state: {next} -> {restored}");
    return restored;
}

var start = EngineerCycle.Decode(0);
Check(start is { Phase: 1, Round: 0, Tick: 0 }, "Spawn clock");
foreach (int maximum in new[] { 100, 44064, 59486 })
{
    int high = maximum * 70 / 100, low = maximum * 35 / 100;
    foreach (var (life, phase) in new[] { (high + 1, 1), (high, 2), (low + 1, 2), (low, 3) })
        Check(start.Next(life, maximum, 0).Phase == phase, $"Threshold {life}/{maximum}");
}

foreach (var (phase, life, length, overload) in new[] { (1, 100, 240, 330), (2, 70, 210, 300), (3, 35, 180, 240) })
foreach (var (broken, rounds) in new[] { (0, 4), (1, 3), (2, 3), (3, 2) })
{
    var state = start;
    for (int round = 0; round < rounds; round++)
    {
        var events = new List<string>();
        for (int tick = 1; tick <= length; tick++)
        {
            state = Step(state, life, broken);
            Check(state.Phase == phase && state.Round == round && state.Tick == tick,
                $"P{phase}, broken={broken}, expected round {round} tick {tick}, got {state}");
            if (state.Rail) events.Add((state.Vertical ? "V" : "R") + tick);
            if (state.Cross) events.Add("X" + tick);
            if (state.Hammer) events.Add("H" + tick);
            if (state.Volley) events.Add("F" + tick);
            Check(state.Drone == (round == 0 && tick == 150), $"Drone at {state}");
        }

        string expected = (phase, round % 2) switch
        {
            (1, _) => "R1 H81 F155",
            (2, 0) => "R1 F1 H31 F125",
            (2, 1) => "V1 F1 H31 F125",
            (3, 0) => "X1 H61",
            _ => "V1 F1 H31 F96"
        };
        string actual = string.Join(" ", events);
        Check(actual == expected, $"P{phase} round {round}: {actual} vs {expected}");
    }

    state = Step(state, life, broken);
    Check(HaloTiming.Vent(state) == 0 && HaloTiming.Vent(state with { Tick = state.Tick + 32 }) == 1,
        "Cold ring must dissipate before the closure countdown");
    for (int tick = -overload; tick < 0; tick++)
    {
        Check(state.Tick == tick && !state.Rail && !state.Hammer && !state.Volley && !state.Cross && !state.Drone,
            $"Overload expected tick {tick}, got {state}");
        state = Step(state, 1, broken);
    }
    Check(state is { Phase: 3, Round: 0, Tick: 0 } && Step(state, 1).Cross, "Reassembly after burst damage");
}

var mid = Step(new EngineerCycle(2, 1, 125), 35, 1);
Check(mid is { Phase: 3, Round: 1, Tick: 1, Cross: true }, "Odd-round switch must lead with cross");
for (int i = 0; i < 180; i++) mid = Step(mid, 35, 1);
Check(mid is { Round: 2, Tick: 1, Cross: false, Rail: true }, "Cross must alternate");
Check(Step(mid, 35, 3).Tick == -240, "Last arm destroyed after two rounds");
Check(Step(new EngineerCycle(1, 1, 240), 70, 3).Tick == -330, "Earned opening takes priority");
Check(Step(new EngineerCycle(1, 1, 240), 70, 1) is { Phase: 2, Round: 2, Tick: 1 },
    "Switch at boundary must credit the completed round");
Console.WriteLine("Engineer checks passed: sprite dimensions, halos, thresholds, schedules, arm loss, overload, phase transitions and sync.");
