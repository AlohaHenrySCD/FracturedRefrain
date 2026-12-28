using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.Hardmode.NightShift;
using FracturedRefrain.Common.Hardmode.Engineer;

int checks = 0;
void Check(bool pass, string reason)
{
    ++checks;
    if (!pass) throw new InvalidOperationException(reason);
}

void CheckSheet(string name, int width, int height, int frames = 1)
{
    byte[] png = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Engineer", name + ".png"));
    Check(png.Length >= 24 && BinaryPrimitives.ReadUInt64BigEndian(png) == 0x89504e470d0a1a0aUL &&
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == width &&
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == height * frames,
        $"{name}.png must have {frames} vertical frame(s) of {width}x{height}");
}

SalvoChecks.Run(Check);
Check(EngineerCycle.RivetDamage * 6 == 156 && EngineerCycle.ArcDamage * 6 == 210 &&
    EngineerCycle.RailDamage * 6 == 228 && EngineerCycle.HammerDamage * 6 == 228 &&
    EngineerCycle.FenceDamage * 6 == 234 && EngineerCycle.CrossDamage * 6 == 240, "Master factory hazards");
Check(EngineerCycle.Dive - EngineerCycle.Lock == 44 && EngineerCycle.Impact - EngineerCycle.Dive == 14 &&
    EngineerCycle.Impact == 140, "Hammer telegraph, descent and unchanged landing tick");
CheckSheet("ChiefEngineer", 480, 336, 2);
CheckSheet("ArcBee", 52, 56);
CheckSheet("HammerArm", 82, 78);
CheckSheet("RailArm", 70, 70);
CheckSheet("OverclockWelder", 52, 52);

int solo = EngineerCycle.Scale(EngineerCycle.Hull * 3, 1, .85f);
int duo = EngineerCycle.Scale(EngineerCycle.Hull * 3, 1.35f, .85f);
Check(solo == 77112 && duo == 104101, "Master health");
foreach (Unit unit in Enum.GetValues<Unit>())
{
    int hp = EngineerCycle.Scale(EngineerCycle.Life(unit) * 3, 1, .85f);
    Check(hp is >= 2600 and <= 4800, $"Master {unit} health");
    foreach (int maximum in new[] { solo, duo })
    {
        int damage = EngineerCycle.Feedback(1, maximum, maximum, unit);
        int percent = unit switch { Unit.Bee => 3, Unit.Hammer => 5, _ => 4 };
        Check(Math.Abs(damage - maximum * percent / 100d) <= .5, $"True damage {unit}");
    }
}
Check(EngineerCycle.Stun == 90 && EngineerCycle.Expose > EngineerCycle.Stun, "Welder overload");

foreach ((int life, int expected) in new[] { (100, 1), (71, 1), (70, 2), (36, 2), (35, 3), (1, 3) })
    Check(EngineerCycle.Phase(life, 100) == expected, $"Phase at {life}%");
foreach (int maximum in new[] { 100, solo, duo })
{
    foreach ((int phase, int percent) in new[] { (1, 70), (2, 35) })
    {
        int gate = maximum * percent / 100;
        foreach (Unit unit in Enum.GetValues<Unit>())
        {
            Check(EngineerCycle.Feedback(phase, gate + 1, maximum, unit) == 1, "Cap feedback at one HP above gate");
            Check(EngineerCycle.Feedback(phase, gate, maximum, unit) == 0 &&
                EngineerCycle.Feedback(phase, gate - 1, maximum, unit) == 0, "No overflow at or below gate");
        }
        int life = gate + maximum * 6 / 100;
        life -= EngineerCycle.Feedback(phase, life, maximum, Unit.Hammer);
        Check(life > gate && EngineerCycle.NextPhase(phase, life, maximum) == phase, "First overload stays in phase");
        life -= EngineerCycle.Feedback(phase, life, maximum, Unit.Bee);
        int next = EngineerCycle.NextPhase(phase, life, maximum);
        Check(life == gate && next == phase + 1 && EngineerCycle.ClearField(phase, next, 0),
            "Consecutive overloads stop at gate and retire formation immediately");
    }
    Check(EngineerCycle.Feedback(3, 1, maximum, Unit.Welder) == 1, "Lethal final overload");
}
Check(EngineerCycle.NextPhase(1, 1, 100) == 2 && EngineerCycle.NextPhase(2, 1, 100) == 3,
    "Advance only one phase per transition");
Check(EngineerCycle.NextPhase(3, 36, 100) == 3, "Welding cannot lower phase");
Check(!EngineerCycle.ClearField(3, 2, 0), "Welding cannot rewind phase");
Check(EngineerCycle.ClearField(2, 2, 1) && !EngineerCycle.ClearField(2, 2, 2) &&
    EngineerCycle.Retreat == 900, "Empty arena clears once before retreat");

// Run ten complete waves with no kills. A phase change keeps unrelated slot occupants.
var field = new List<(int owner, int stamp, Unit role)> { (3, 42, Unit.Hammer), (4, 43, Unit.Prism) };
bool Ours((int owner, int stamp, Unit role) item) => EngineerCycle.Owns(3, 43, item.owner, item.stamp);
for (int phase = 1; phase <= 3; ++phase)
{
    if (EngineerCycle.ClearField(phase - 1, phase, 0)) field.RemoveAll(Ours);
    Check(field.Count == 2 && !field.Any(Ours), "Scoped cleanup");
    for (int clock = 1; clock <= 7200; ++clock)
    {
        if (EngineerCycle.Wave(phase, clock) is not Unit role) continue;
        for (int i = 0; i < 2; ++i)
        {
            int count = field.Where(Ours).Count(x => x.role == role);
            if (EngineerCycle.CanDeploy(field.Count(Ours), count, role, field.Count, 200))
                field.Add((3, 43, role));
        }
        Check(field.Count(Ours) <= 6, "Formation overflow");
    }
    Check(field.Count(Ours) == (phase == 1 ? 3 : 6), "Full formation");
}
Check(!EngineerCycle.CanDeploy(0, 0, Unit.Bee, 188, 200) &&
    !EngineerCycle.CanDeploy(6, 0, Unit.Hammer, 8, 200), "NPC reserves");
Check(EngineerCycle.CanFire(95, 935, 1000) && !EngineerCycle.CanFire(96, 100, 1000) &&
    !EngineerCycle.CanFire(0, 936, 1000), "Projectile reserves");
Check(!EngineerCycle.Owns(1, 0, 1, 0), "Reject missing encounter");

for (int age = 1; age <= 192; ++age)
{
    Check(!EngineerCycle.WarnReverse(age, false) &&
        EngineerCycle.WarnReverse(age, true) == (age is >= 96 and < 120), "Master-only braking cue");
    float sweep = EngineerCycle.CrossAngle(age, false);
    float previous = EngineerCycle.CrossAngle(age - 1, false);
    Check(age <= 48 ? sweep == previous : sweep > previous, "Stationary warning, then forward sweep");
    Check(EngineerCycle.CrossAngle(age, true) == EngineerCycle.CrossAngle(age <= 120 ? age : 240 - age, false),
        "Master keeps sweeping during the cue and retraces the arc after frame 120");
}
int outside = 0;
for (int tick = 1; tick <= 46; ++tick)
{
    outside = EngineerCycle.OutsideTicks(outside, true, true, -961);
    Check(EngineerCycle.FenceHits(outside) == (tick > 45), "Fence grace");
}
Check(EngineerCycle.OutsideTicks(outside, true, true, 960) == 0 &&
    EngineerCycle.OutsideTicks(1, true, true, 950) == 0 &&
    EngineerCycle.OutsideTicks(1, false, true, 1200) == 0, "Re-entry and warmup");

foreach (int quota in new[] { ShiftRules.SoloQuota, ShiftRules.GroupQuota })
{
    bool single = quota == ShiftRules.SoloQuota;
    int interval = ShiftRules.Interval(quota);
    Check(single ? interval is >= 90 and <= 120 : interval is >= 75 and <= 95, "Continuous wave pacing");
    Check(ShiftRules.CrewLimit(quota) == (single ? 4 : 5), "Active worker cap");
    int parts = Enumerable.Range(1, quota).Count(ShiftRules.DropsPart) + ShiftRules.CheckoutParts;
    Check(3 * parts == (single ? 24 : 30), "More orders preserve total part rewards");
    int ticks = 3 * (quota - 1) * ShiftRules.Interval(quota) + 2 * ShiftRules.Break + ShiftRules.Arrival;
    Check(ticks is >= 5400 and <= 7200, "Three shifts and arrival");
}
Check(!ShiftRules.NightLocked(true, true) && !ShiftRules.NightLocked(true, false), "Direct retries ignore night lock");
Check(ShiftRules.NightLocked(false, true) && !ShiftRules.NightLocked(false, false), "One maintenance run per night");
Check(ShiftRules.Connected(10, false) && !ShiftRules.Connected(10, true) && !ShiftRules.Connected(9, false),
    "Packet 197 rejects disconnecting and joining clients");
Check(ShiftRules.Countdown(1, false) == 1 && ShiftRules.Countdown(1, true) == 0 &&
    ShiftRules.Countdown(0, true) == 0, "Pause at last arrival tick, resume once");
Check(ShiftRules.Arrival == 300, "Five seconds before spawn");
Check(ShiftRules.Unlocked(false, true) && ShiftRules.Unlocked(true, false) &&
    !ShiftRules.Unlocked(false, false), "Legacy win, first sight and missing key");
foreach (bool direct in new[] { false, true })
foreach (bool nearby in new[] { false, true })
foreach (bool alive in new[] { false, true })
{
    int life = 32, delay = 600;
    bool sick = true;
    if (ShiftRules.Restore(direct, nearby, alive))
        ShiftRules.Refill(ref life, 500, ref delay, () => sick = false);
    Check(!direct && nearby && alive ? life == 500 && delay == 0 && !sick : life == 32 && delay == 600 && sick,
        "Restore only living participants after clock-out");
}
Console.WriteLine($"Engineer: {checks} checks passed. Master HP {solo}/{duo}.");
