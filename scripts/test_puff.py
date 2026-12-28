"""Run the same deterministic rules as Captain Puff without starting Terraria."""
from pathlib import Path
from shutil import copyfile
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
with TemporaryDirectory() as tmp:
    work = Path(tmp)
    copyfile(root / "Common/Hardmode/Puff/PuffRules.cs", work / "PuffRules.cs")
    (work / "PuffTests.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""")
    (work / "Program.cs").write_text("""
using System;
using static FracturedRefrain.Common.Hardmode.Puff.PuffRules;
static void Check(bool valid, string test)
{
    if (!valid) throw new Exception(test);
}
Check(Phase(601,1000)==1 && Phase(600,1000)==2 && Phase(251,1000)==2 &&
      Phase(250,1000)==3 && Phase(1,1000)==3, "phase thresholds");
Check(!Fake(1) && Fake(2) && !Fake(3), "midnight decoy only");
Check(!Window(50,66) && Window(51,66) && Window(81,66) && !Window(82,66), "serve margin");
Check(!Window(0,46) && Window(31,46), "no instant relay");
ulong stamp = ulong.MaxValue;
Check(Claim(1,255,42,ref stamp) && !Claim(2,255,42,ref stamp), "single winner");
Check(!Claim(1,1,75,ref stamp) && Claim(2,1,75,ref stamp) &&
      !Claim(3,1,75,ref stamp), "partner only, once");
Check(Stun*Multiplier(false)==210 && Stun*Multiplier(true)==420, "stagger");
Check(Life*3==39000 && Contact*3==126 && Normal*6==144 && Heavy*6==210, "master scaling");
Check(Bound(true,5,10,5,10) && !Bound(false,5,10,5,10) &&
      !Bound(true,5,11,5,10) && !Bound(true,6,10,5,10), "retreat and slot reuse");
Check(InsideGap(-76,76) && !InsideGap(-77,0) && !InsideGap(0,77), "wave lips");
Check(RingTicks==14 && JetTicks==30, "charge durations");
Check(RingCue(-54,RingTicks)==(0,0) && RingCue(0,RingTicks)==(0,0), "no wake in windup");
for (int i=1; i<=5; i++)
{
    Check(RingCue(i*RingTicks-1,RingTicks)==(i-1,13) && RingCue(i*RingTicks,RingTicks)==(i,14), "gold advances on crossing");
    Check(RingCue(i*RingTicks+1,RingTicks)==(i,1), "wake resets on a turn");
}
Check(Surge(0,3,0)==0 && Surge(1,3,0)==30, "no replay on late join, direct finale still surges");
int surge = Surge(1,2,0);
for (int i=1; i<=31; i++)
{
    surge = Surge(2,2,surge);
    Check(surge==Math.Max(0,30-i), "surge drains without repeating");
}
for (int mask = 0; mask < 16; mask++)
{
    bool Allows(bool fake) => AcceptShot(fake, (mask&1)!=0, (mask&2)!=0, (mask&4)!=0, (mask&8)!=0);
    Check(Allows(false) && Allows(true)==(mask==0), "automatic summons only hit real balls");
}
int empty = 0;
for (int i=1; i<120; i++) Check(!Retreat(false, ref empty), "grace");
Check(!Retreat(true, ref empty) && empty==0, "return resets grace");
for (int i=1; i<=120; i++) Check(Retreat(false, ref empty)==(i==120), "retreat deadline");
Console.WriteLine("Puff rules passed");
""")
    run(["dotnet", "run", "--project", str(work)], check=True)
