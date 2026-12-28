"""Run the same deterministic rules as the coast arsenal without starting Terraria."""
from pathlib import Path
from shutil import copyfile
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
with TemporaryDirectory() as tmp:
    work = Path(tmp)
    copyfile(root / "Common/Hardmode/CoastRules.cs", work / "CoastRules.cs")
    (work / "CoastTests.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""")
    (work / "Program.cs").write_text("""
using System;
using static FracturedRefrain.Common.Hardmode.CoastRules;
static void Check(bool valid, string test)
{
    if (!valid) throw new Exception(test);
}
Check(CanParry(90, false, 0) && CanParry(73, false, 0) && !CanParry(72, false, 0), "18 tick window");
Check(!CanParry(90, true, 0) && Lockout > Immunity && !CanParry(90, false, 1), "no chained immunity");
int live = 0;
for (int i = 0; i < 8; i++)
{
    if (ReplaceAnchor(live)) live--;
    live++;
    Check(live == Math.Min(3, i+1), "three anchors");
}
live--;
Check(!ReplaceAnchor(live), "vacated anchor slot");
int a = 0, b = 0;
Check(!Cross(ref a) && !Cross(ref b) && !Cross(ref a) && Cross(ref a) && a == 0 && b == 1, "pair counters");
int pearls = 0, ticks = 0;
for (int i = 1; i <= 840; i++)
{
    Recharge(ref pearls, ref ticks);
    Check(pearls == Math.Min(3, i / 210), "recharge");
}
Check(Spend(ref pearls) && Spend(ref pearls) && Spend(ref pearls) && !Spend(ref pearls) && pearls == 0, "shared pool");
for (int rate = 1; rate <= 5; rate++)
{
    int extra = 0;
    for (int i = 0; i < 240; i++) extra += ExtraSteps(i % 20, rate);
    Check(extra == rate * 36, "15% frenzy");
}
Console.WriteLine("OK: coast rules");
""", encoding="utf-8")
    run(["dotnet", "run", "--project", str(work)], check=True)
