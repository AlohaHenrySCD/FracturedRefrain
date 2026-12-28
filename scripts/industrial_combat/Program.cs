using System;
using FracturedRefrain.Common.Hardmode.NightShift;
using static FracturedRefrain.Common.Hardmode.Foundry.FoundryCombatRules;

int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
    checks++;
}

Check(Duration == 2700 && Integrity == 5, "45 seconds at 60 Hz");
foreach (bool active in new[] { false, true })
{
    float elapsed = 0, hp = 2;
    int age = 0, valves = 0;
    while (++elapsed < Duration)
    {
        ++age;
        if (!ValveDue(age)) continue;
        Check(age == 300 + 480 * valves++, "Independent spawn clock");
        if (!active) continue;
        float slot = 0, before = elapsed;
        Check(!Quench(ref slot, 1, ref elapsed, ref hp), "Wrong blank");
        Check(Quench(ref slot, 0, ref elapsed, ref hp) && elapsed == before + 180 &&
            hp == Math.Min(2 + valves, 5), "Repair and advance");
        Check(!Quench(ref slot, 0, ref elapsed, ref hp), "Duplicate kill");
    }
    Check(age + 1 == (active ? 1980 : 2700) && valves == (active ? 4 : 5), "Fast and passive clears");
}
float last = Duration - 1, health = 0, owner = 3;
Check(!Quench(ref owner, 3, ref last, ref health) && health == 0, "Cannot revive a broken blank");
health = 1;
Check(Quench(ref owner, 3, ref last, ref health) && health == 2 && last == Duration, "Last tick clamp");
Check(GearImpact(0) == 96 && GearImpact(1) == 96 && GearImpact(2) == 138 && Fuse >= 30, "Forecast and fuse");

foreach (int d in new[] { -1, 1 })
{
    Check(TankHit(d, d, false) && !TankHit(d, -d, false) && !TankHit(d, d, true), "Porter one-shot tank");
    Check(ShiftRules.BatteryHit(d, d, false) && !ShiftRules.BatteryHit(d, -d, false) &&
        !ShiftRules.BatteryHit(d, d, true), "Cart one-shot battery");
}
Check(ShiftRules.ArcTicks == 90 && ShiftRules.GridTicks >= 30, "Stun and grid");
Check(ShiftRules.Welding(1, true) && !ShiftRules.Welding(0, true) && !ShiftRules.Welding(1, false), "Live weld");
var original = new { Slot = 5, Crew = 1, Stage = 2 };
var replacement = new { Slot = 5, Crew = 1, Stage = 2 };
var bound = original;
float progress = 89;
Check(!ShiftRules.ChangeReceiver(ref bound, original, ref progress) && progress == 89, "Same target keeps progress");
Check(!ShiftRules.Welding(progress, ShiftRules.SameReceiver(bound, replacement)), "Reused slot cannot take backlash");
Check(ShiftRules.ChangeReceiver(ref bound, null, ref progress) && progress == 0 && bound == null,
    "Invalidated receiver breaks the weld before the next repair");
Check(ShiftRules.ChangeReceiver(ref bound, replacement, ref progress) && ShiftRules.SameReceiver(bound, replacement)
    && !ShiftRules.Welding(progress, true), "Replacement starts from zero");
foreach (int side in new[] { -1, 1 })
    Check(ShiftRules.OverloadDirection(.99f * side) == 0 && ShiftRules.OverloadDirection(side) == side,
        "Centered overload ignores facing");
foreach (int limit in new[] { 12, 16 })
    Check(ShiftRules.FinalOrder(limit, limit - 1, 0) && !ShiftRules.FinalOrder(limit, limit - 1, 1)
        && !ShiftRules.FinalOrder(limit, limit - 2, 0), "Exactly one final order");
Check(Recovery(false) == 90 && Recovery(true) < 90, "Missed press");
Check(!Whistling(209) && Whistling(210) && Whistling(269) && !Whistling(270), "Interrupt window");
foreach (int bit in new[] { 0, 1 })
{
    int confused = Order(Order(bit, 240), -ConfusionTicks);
    Check(confused < 0 && (confused & 1) == bit && confused + 240 == bit, "Summon flag through reversal");
}
// Hostile shots get vanilla's x2 before Master mode's x3, NPC contact only gets x3.
Check(ShiftRules.Contact(36) * 3 == 72 && ShiftRules.Contact(24) * 3 == 48 &&
    ShiftRules.Contact(23) * 3 == 45, "Master contact and rounding");
Check(ShiftRules.RivetDamage * 6 == 60 && ShiftRules.SteamDamage * 6 == 72, "Warmup damage");
Check(Hammer * 6 == 132 && Rain * 6 == 102 && Blast * 6 == 114 && Spear * 6 == 108 && Spill * 6 == 84,
    "Master hostile projectile damage before defense");
Console.WriteLine($"Industrial combat: {checks} checks passed.");
