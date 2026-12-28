"""Check festival content references and run the live Masquerade counters in isolation."""
from pathlib import Path
import re
from shutil import copyfile
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
hardmode = root / "Common/Hardmode"
arsenal = hardmode / "Arsenal"
wardrobe = hardmode / "Wardrobe"
removed = """
Silhouette RunawayProjector LanternParade HeadlessBequest SkatingStarter AbsoluteZero
FilmCut FilmShadow ShadowWound FilmProjector FilmFrame LanternWhip ParadeLight LanternFlame
PumpkinShade IceSkater
""".split()
stale = re.compile(r"\b(" + "|".join(removed) + r")\b")
for folder, glob in [("Common", "*.cs"), ("Content", "*.cs"), ("Localization", "*.hjson")]:
    for path in (root / folder).rglob(glob):
        assert not stale.search(path.read_text(encoding="utf-8")), path
assert not (arsenal / "Film.cs").exists()
for name in removed:
    assert not (arsenal / f"{name}.png").exists(), name

def read(path):
    return path.read_text(encoding="utf-8")

code = "\n".join(map(read, arsenal.glob("*.cs")))
for asset in arsenal.glob("*.png"):
    assert re.search(r"\bclass " + asset.stem + r"\b", code), asset
for name in ["SiegeBreaker", "CavalryRush", "HammerBlast", "PolarFuneral", "GlacialFork",
             "Iceberg", "PaperDragonslayer", "DragonWhip", "PaperDragon"]:
    assert (arsenal / f"{name}.png").is_file() and f"class {name} " in code, name
for ingredient in ["FilmScrap", "FrostGear"]:
    assert f"AddIngredient<{ingredient}>(2)" in read(wardrobe / "Accessories.cs")
for ingredient in ["FilmScrap", "HarvestWax"]:
    assert f"AddIngredient<{ingredient}>(body ? 4 : 3)" in read(wardrobe / "Armor.cs")
for lang in ["zh-Hans", "en-US"]:
    labels = read(root / "Localization" / lang / "Mods.FracturedRefrain.Wardrobe.hjson")
    for key in ["MaskStrike.DisplayName", "Mask0", "Mask1", "Mask2", "Mask3"]:
        assert key + ":" in labels
hooks = read(wardrobe / "WardrobeCombat.cs")
assert "proj.owner == Player.whoAmI && proj.friendly && !proj.hostile && proj.ModProjectile is not MaskStrike" in hooks
mask = read(wardrobe / "Masquerade.cs")
assert "if (!Owner || Set != Suit.Masque" in mask and "target.GetGlobalNPC<Arsenal.AnchorLife>() == strawLife" in mask
assert "masque.Ready(90)" in mask and "masque.Ready(24)" in mask
boost = read(wardrobe / "ExplorationArmor.cs")
assert "strike.HastePulse ||" in boost and "Echo.Pollen" in boost and "ProjectileType<SirenPulse>()] == 0" in boost
assert "HastePulse => initialized &&" in mask and "Projectile.timeLeft = 50;" in mask
assert "source) => Initialize(received: false)" in mask and "if (!initialized) Initialize(received: true)" in mask
assert "Projectile.position += new Vector2(offset)" in mask and "Projectile.width = Projectile.height = size" in mask
assert "Projectile.Resize(" not in mask

with TemporaryDirectory() as tmp:
    work = Path(tmp)
    copyfile(wardrobe / "MasqueRules.cs", work / "MasqueRules.cs")
    (work / "Masks.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""")
    (work / "Program.cs").write_text("""
using System;
using FracturedRefrain.Common.Hardmode.Wardrobe;
void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
var a = new MasqueRules();
var b = new MasqueRules();
void Wait(int frames) { while (frames-- > 0) a.Tick(); }
for (int i = 0; i < 10; i++) a.Hunt();
Wait(179);
Check(a.Stacks == 5 && b.Stacks == 0, "stack cap and ownership");
a.Hunt();
Wait(179);
Check(a.Stacks == 5, "refresh");
Wait(1);
Check(a.Stacks == 0, "expiry");
foreach (int frames in new[] {24, 90}) {
    Check(a.Ready(frames), "initial strike");
    a.Reset();
    Wait(frames - 1);
    Check(!a.Ready(frames), "swap bypass");
    Wait(1);
}
a.Pay(79);
Check(!a.Cast(false, out _), "under threshold");
a.Pay(1);
Check(a.Cast(true, out int amount) && amount == 6, "simultaneous crit and mana");
Check(!a.Cast(true, out _) && b.Cast(true, out int free) && free == 0, "no repeat or shared refund");
Wait(30);
Check(!a.Cast(false, out _), "threshold consumed once");
a.Pay(165);
for (int i = 0; i < 2; i++) {
    Check(a.Cast(false, out _), "banked casts");
    Wait(30);
}
a.Pay(75);
Check(a.Cast(false, out _), "carry remainder");
Wait(30);
a.Pay(80);
a.Reset();
Check(!a.Cast(false, out _), "swap clears mana");
for (int i = 0; i < 7; i++) Check(!a.Volley(false), "early minion volley");
Check(a.Volley(false) && !a.Volley(true), "eighth hit and whip lockout");
Wait(59);
Check(!a.Volley(true), "early whip");
Wait(1);
Check(a.Volley(true), "whip");
foreach (bool claw in new[] {false, true}) {
    var local = MasqueRules.StrikeBounds(claw, 14, received: false);
    Check(local.Size == (claw ? 46 : 152), "attack diameter");
    var remote = MasqueRules.StrikeBounds(claw, 14, received: true);
    Check(remote.Size == local.Size && remote.Offset == 0, "preserve packet top-left");
    foreach (float center in new[] {132.5f, -42.25f}) {
        float sent = center - 7 + local.Offset;
        Check(sent + local.Size / 2 == center, "spawn center");
        Check(sent + remote.Offset + remote.Size / 2 == center, "first remote AI center");
        // Later packets overwrite position without rerunning initialization.
        sent += 18;
        Check(sent + remote.Size / 2 == center + 18, "resync center");
    }
}
foreach (bool remote in new[] {false, true})
foreach (bool higherSlot in new[] {false, true}) {
    int life = remote ? 90 : 50;
    int extra = 0;
    Check(!MasqueRules.Haste(life), "no pulse before first update");
    if (!higherSlot) {
        // Lower slots wait until the next tick before their first AI.
        if (MasqueRules.Haste(life)) extra++;
    }
    if (remote) life = 50;
    while (--life > 0) if (MasqueRules.Haste(life)) extra++;
    Check(extra == 6, "six pulses regardless of projectile order or receiving side");
}
for (int i = 50; i <= 90; i++) Check(!MasqueRules.Haste(i), "ignore default lifetime");
Console.WriteLine("OK: festival cleanup and Masquerade rules");
""", encoding="utf-8")
    run(["dotnet", "run", "--project", str(work)], check=True)
