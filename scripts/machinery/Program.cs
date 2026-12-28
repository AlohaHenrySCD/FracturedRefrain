using System;
using static FracturedRefrain.Common.Hardmode.Arsenal.MachineRules;

int checks = 0;
void Check(bool result, string name)
{
    if (!result) throw new Exception(name);
    checks++;
}

int attached = 0;
for (int i = 0; i < 100; i++)
{
    if (EvictRivet(attached)) attached--;
    attached++;
}
Check(attached == 18 && Residence == 360, "rivet eviction");
Check(Overclock(9) == 0 && Overclock(10) == 180 && Overclock(18) == 180, "overclock");
Check(RivetInterval == 9 && OverclockSpeed == 1.25f, "rivet cadence");
Check(Burst(1) == .7f && Burst(8) == 5.6f && Burst(8) == Burst(18), "shared life cap");
Check(!ReplacePole(1) && ReplacePole(2) && PoleLife == 480, "two per polarity");
Check(!Detonate(true, 2, 0) && !Detonate(false, 2, 2) && Detonate(true, 1, 1), "grid");
for (int slots = 1; slots <= 12; slots++)
{
    Check(Bees(slots, true) == (slots < 3 ? 0 : 2), "drones");
    Check(Bees(slots, false) == 0, "cleanup");
    Check(Salvo(slots) == (slots >= 5), "salvo");
}
Check(Pressure(90, false) == 100 && Pressure(70, true) == 100, "both furnace inputs");
Check(Pressure(Pressure(0, true), false) == 45, "mixed pressure");
Check(!Charged(3) && Charged(4) && !Charged(0), "rail threshold");
Check(Chain(1, false) && !Chain(1, true) && !Chain(2, false) && !Chain(0, false), "non-recursive arcs");
Check(RushCooldown == 150, "rush cooldown");
int waves = 0, last = 0;
foreach (int animation in new[] { 0, 17, 16, 2, 1, 17, 16, 0 })
{
    if (Swing(last, animation, true, 100)) waves++;
    last = animation;
}
Check(waves == 2 && !Swing(0, 10, false, 100) && !Swing(0, 10, true, 0), "melee swing edges");
// One shared arc between the two drones. Each sweep hits the target once.
static double FactoryDps(int slots)
{
    double guns = (int)(FactoryDamage * Gun(slots)) * 120.0 / GunInterval;
    double arc = Bees(slots, true) == 2 ? FactoryDamage * 60.0 / DroneInterval : 0;
    double salvo = Salvo(slots)
        ? (3 * (int)(FactoryDamage * Cannon) + (int)(FactoryDamage * Ray)) * 60.0 / SalvoInterval : 0;
    return guns + arc + salvo;
}
Check(GunInterval == 25 && DroneInterval == 18 && SalvoInterval == 90, "factory cadence");
Check(Math.Round(FactoryDps(1)) == 168, "single module");
Check(Math.Round(FactoryDps(3)) == 673, "drone threshold");
Check(Math.Round(FactoryDps(5)) == 1265, "salvo threshold");
Check(Math.Round(FactoryDps(9)) == 1687, "nine-slot stationary target");
for (int slots = 2; slots <= 12; slots++)
    Check(FactoryDps(slots) > FactoryDps(slots - 1), "each module adds damage");
Console.WriteLine($"{checks} machinery checks passed");
