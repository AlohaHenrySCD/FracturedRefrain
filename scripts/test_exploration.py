"""Run the same deterministic rules as the exploration equipment without starting Terraria."""
from pathlib import Path
from shutil import copyfile
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
# Check tML hook wiring separately from the standalone numerical rules below.
hardmode = root / "Common/Hardmode"
armor = (hardmode / "Wardrobe/ExplorationArmor.cs").read_text(encoding="utf-8")
aura, transient = armor.split("public sealed class ExplorationAura : ExplorationEffect")[1].split(
    "public class ExplorationEffect : WardrobeProjectile")
assert "kind is Echo.Sun or Echo.Reaper or Echo.Shield" in armor
assert "Projectile.netImportant = true" in aura and "netImportant" not in transient
assert "icon.ai[2] = state" in armor and "icon.netUpdate = true" in armor
assert "hitDelay" not in armor and "LaunchScythe(ref scytheDelay)" in armor
# Run the actual mark, stacking, damage and serialization hooks with a simulated NPC slot.
with TemporaryDirectory() as tmp:
    work = Path(tmp)
    source = (hardmode / "Arsenal/Companions.cs").read_text(encoding="utf8")
    hooks = source[source.index("public sealed class AncientBee :"):]
    (work / "Hooks.cs").write_text("using System.Numerics;\n" + hooks.replace("public override ", "public "), encoding="utf8")
    copyfile(root / "scripts/venom/Program.cs", work / "Program.cs")
    (work / "Venom.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>""")
    run(["dotnet", "run"], cwd=work, check=True)

with TemporaryDirectory() as tmp:
    work = Path(tmp)
    copyfile(root / "Common/Hardmode/ExplorationRules.cs", work / "ExplorationRules.cs")
    (work / "ExplorationTests.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""")
    (work / "Program.cs").write_text("""
using System;
using static FracturedRefrain.Common.Hardmode.ExplorationRules;
static void Check(bool valid, string test)
{
    if (!valid) throw new Exception(test);
}
int depth = 0;
while (CanRefract(depth) && depth < 100) depth++;
Check(depth == 2 && !CanRefract(3), "two prisms cannot bounce indefinitely");
for (int count = 0; count <= 8; count++)
{
    int[] hits = new int[5];
    for (int i = 0; i < 5; i++)
    {
        int index = EyeTarget(i, count, 1);
        Check(EyeTarget(i, count, 2) == index, "second volley splits");
        Check(EyeTarget(i, count, 3) == (count == 0 ? -1 : 0), "third volley focuses nearest");
        if (count == 0) Check(index == -1, "free aim");
        else hits[index]++;
    }
    for (int i = 0; i < Math.Min(count, 5); i++)
        Check(hits[i] >= 1 && hits[i] <= Math.Ceiling(5d / count), "balanced locks");
    if (count == 1) Check(hits[0] == 5, "five arrows on boss");
}
for (int round = 1; round <= 3; round++)
{
    int rings = 0;
    for (int i = 0; i < 5; i++)
        if (RingCarrier(i, round)) rings++;
    Check(rings == (round == 3 ? 1 : 0), "one ring carrier on focus only");
}

// Horizontal cross-section through an 80x80 target. Build the whole cast before any hits,
// then debit the intersecting rays in either projectile slot order.
static int Trace(BeamCast cast, int npc, int center, bool reverse, params int[] path)
{
    var rays = new System.Collections.Generic.List<int>();
    for (int d = 0; d < path.Length - 1; d++)
    {
        int ray = cast.RayDamage(d);
        if (Math.Max(path[d], path[d+1]) < center - 40 || Math.Min(path[d], path[d+1]) > center + 40)
            continue;
        for (int i = 0; i < (d == 0 ? 1 : 3); i++) rays.Add(ray);
    }
    if (reverse) rays.Reverse();
    int sum = 0;
    foreach (int ray in rays)
        if (cast.CanHit(npc)) sum += cast.Take(npc, ray);
    return sum;
}
foreach (bool reverse in new[] { false, true })
{
    var direct = new BeamCast(138, 2);
    Check(Trace(direct, 0, 100, reverse, 0, 1500) == 138 &&
          Trace(direct, 1, 700, reverse, 0, 1500) == 138, "direct penetration");
    Check(Trace(new BeamCast(138, 2), 0, 340, reverse, 0, 320, 1820) == 288, "one enclosed prism");
    var cast = new BeamCast(138, 2);
    Check(Trace(cast, 0, 340, reverse, 0, 320, 360, 1860) == 330, "two enclosed prisms");
    Check(Trace(cast, 1, 600, reverse, 0, 320, 360, 1860) == 330, "independent second enemy");
    Check(Trace(new BeamCast(138, 2), 0, 340, reverse, 0, 320, 360, 1860) == 330, "new cast or player");
    Check(Trace(new BeamCast(138, 2), 0, 160, reverse, 0, 320, -1180) == 288, "fold back");
    Check(Trace(new BeamCast(138, 2), 0, 160, reverse, 0, 320, 360, -1140) == 330, "double fold back");
}
bool pending = true;
Check(ClaimShieldHeal(ref pending, 400 - 60, false) && !pending, "heal after damage from full");
Check(!ClaimShieldHeal(ref pending, 300, false), "no duplicate or later claim");
pending = true;
Check(!ClaimShieldHeal(ref pending, 0, false) && !pending, "lethal damage");
pending = true;
Check(!ClaimShieldHeal(ref pending, 1, true) && !pending, "dead player");
int delay = 0;
Check(LaunchScythe(ref delay) && delay == 16, "scythe starts private cooldown");
for (int i = 0; i < 16; i++, delay--)
    Check(!LaunchScythe(ref delay), "switching back cannot bypass scythe delay");
Check(LaunchScythe(ref delay), "scythe ready");
int beat = 0;
for (int i = 0; i < 12; i++)
{
    beat = Beat(beat, 22);
    Check(beat == i % 3 + 1, "third beat");
}
Check(Beat(2, 43) == 1, "rest resets the organ");
int buds = 0, shields = 0, ticks = 0;
for (int i = 1; i <= 1500; i++)
{
    buds = Grow(buds);
    Check(buds == Math.Min(i, 4), "bud cap");
    Recharge(ref shields, ref ticks);
    Check(shields == Math.Min(i / 360, 3), "shield timer and cap");
}
shields--;
Recharge(ref shields, ref ticks);
Check(shields == 2 && ticks == 1, "no banked shield while full");
Console.WriteLine("OK: exploration rules");
""", encoding="utf-8")
    run(["dotnet", "run", "--project", str(work)], check=True)
