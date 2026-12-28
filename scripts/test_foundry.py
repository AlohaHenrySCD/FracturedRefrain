"""Exercise the foundry rules without loading tModLoader."""
from pathlib import Path
from shutil import copyfile
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
grimm = root / "Common/Hardmode/Foundry/Grimm"
slime = (grimm / "Salvage.cs").read_text(encoding="utf8").split("class MiningSlime : ModProjectile")[1]
load, draw = slime.split("public override bool PreDraw", 1)
assert (grimm / "MiningPick.png").is_file()
assert "!Main.dedServ" in load and load.count("ModContent.Request<Texture2D>") == 1
assert "Unload() => miningPick = null" in load
assert "ModContent.Request" not in draw and "miningPick.Value" in draw

arms = root / "Common/Hardmode/ForgeArms"
for name in ("GreatFurnace", "HellBell", "FurnaceBellows", "ObsidianChandelier"):
    source = (arms / f"{name}.cs").read_text(encoding="utf8")
    assert f"class Overclocked{name} : {name}" in source
    assert f"StockType => ModContent.ItemType<{name}>()" in source
    assert source.count("override int Index") == 1
weapon = (arms / "ForgeWeapon.cs").read_text(encoding="utf8")
assert "result.Prefix(input.prefix)" in weapon and "TryRefit(stock.Refit)" in weapon
assert "NetSend(BinaryWriter writer) => writer.Write(Refit);" in weapon
assert 'tag["ForgeRefit"] = Refit' in weapon

wave = (arms / "ForgeEffects.cs").read_text(encoding="utf8").split("class ForgeBurst")[0]
assert "Projectile.tileCollide = false;" in wave
swing = (arms / "GreatFurnace.cs").read_text(encoding="utf8")
assert "FoundryRules.ReleaseWave" in swing and "Projectile.Center + aim * 96, aim * 14" in swing
gear = (arms.parent / "Wardrobe/FoundryGear.cs").read_text(encoding="utf8")
for fragment in ("Math.Min(0, Player.lifeRegen)", "Player.palladiumRegen = false",
                 "gear.greedy || player.HasBuff<GreedMark>()", "Collision.CanHitLine",
                 "CombatText.DamagedFriendly, before - Player.statLife", "CritDamage += FoundryRules.CriticalDamage"):
    assert fragment in gear, fragment
english = (root / "Localization/en-US/Mods.FracturedRefrain.ForgeArms.hjson").read_text(encoding="utf8")
assert english.count("Whips still release five") == 2

foundry = arms.parent / "Foundry"
station = (foundry / "FoundryStation.cs").read_text(encoding="utf8")
plan = (foundry / "Layout/FoundryPlan.cs").read_text(encoding="utf8")
handler = (arms.parents[1] / "Net/PacketHandler.cs").read_text(encoding="utf8")
for packet, size in (("UnderworldTransit", 2), ("ExpeditionRequest", 7), ("RefitGrant", 6)):
    branch = handler.split(f"if (type == PacketType.{packet})")[1].split("return;")[0]
    assert f"size == {size}" in branch
    if packet == "RefitGrant":
        assert "NetmodeID.MultiplayerClient" in branch
    else:
        assert "NetmodeID.Server" in branch and "Expedition.Connected(whoAmI)" in branch
grimm = (foundry / "Grimm/Grimm.cs").read_text(encoding="utf8")
for check in ("smith.pending != y", "smith.pendingSlot != x", "smith.option != data",
              "Main.GameUpdateCount >= smith.expires", "smith.Preview != p.HeldItem.ModItem",
              "p.Distance(smith.Center) <= 144", "WorkshopRules.MatchesRefit"):
    assert check in grimm
panel = (foundry / "Grimm/RefitPanel.cs").read_text(encoding="utf8")
assert "mouseInterface" not in panel.split("private bool Draw()")[1]
assert "Main.ActiveItems" not in (foundry / "Layout/FoundryWorld.cs").read_text(encoding="utf8")

delivery = (foundry / "FoundryDelivery.cs").read_text(encoding="utf8")
assert "size != 3 || !Expedition.Connected(sender)" in delivery
assert "Player.inventory[slot].type == TypeFor(reward)" in delivery
assert "MessageID.InstancedItem" not in (foundry / "Workshop.cs").read_text(encoding="utf8")
survey = (foundry / "Layout/FoundrySurvey.cs").read_text(encoding="utf8")
assert "outline = preview.Site;" in survey and "available = ClearSite(outline, false);" in survey
assert 'interrupted ? Say("Retry") : GetChat()' in grimm
trial = (foundry / "Combat/FurnaceTrial.cs").read_text(encoding="utf8")
assert "Expedition.InReach(p, x, y)" in trial and "WorkshopRules.InStation(x - furnace.X, y - furnace.Y)" in trial

with TemporaryDirectory() as tmp:
    work = Path(tmp)
    copyfile(arms / "FoundryRules.cs", work / "FoundryRules.cs")
    copyfile(foundry / "WorkshopRules.cs", work / "WorkshopRules.cs")
    # Compile production layout and click resolution against a tiny in-memory tile grid.
    (work / "Grid.cs").write_text("""
using System;
using System.Drawing;
namespace FracturedRefrain.Common.Hardmode.Foundry;
internal enum SlopeType { Solid, SlopeDownRight }
internal static class TileID { internal const ushort Platforms = 19; }
internal static class PaintID { internal const byte None = 0; }
internal class Tile {
    internal SlopeType Slope;
    internal byte TileColor;
    internal bool HasTile, HasActuator = false, IsActuated = false;
    internal byte LiquidAmount = 0;
    internal ushort TileType;
    internal short TileFrameX, TileFrameY;
    internal void ResetToType(ushort id) { HasTile = true; TileType = id; }
}
internal static class Main { internal static Tile[,] tile = new Tile[300, 150]; }
internal static class ModContent { internal static int TileType<T>() => 100; }
internal static class FoundryWorld { internal static Rectangle Bounds; }
""" + station[station.index("internal enum"):station.index("public sealed class")] +
        "internal class FoundryStation {\n" +
        station[station.index("    internal static void Place"):station.index("    private static int Slot")] +
        "}\n" + plan[plan.index("internal readonly struct"):plan.index("    private void Wall")] +
        plan[plan.index("    private void TrimLegacyStair"):plan.index("    private void Backdrop")]
        .replace("private void TrimLegacyStair", "internal void TrimLegacyStair") + "}\n")
    (work / "Tests.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""")
    (work / "Program.cs").write_text("""
using System;
using System.Drawing;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.Foundry;
using static FracturedRefrain.Common.Hardmode.Foundry.WorkshopRules;
using static FracturedRefrain.Common.Hardmode.FoundryRules;
static void Check(bool valid, string test)
{
    if (!valid) throw new Exception(test);
}
for (byte current = 0; current <= 3; current++)
    for (int next = 0; next < 256; next++)
        Check(CanRefit(current, (byte)next) == (next < 4 && current != next), "single slot");
Check(Duration == 600 && Recharge == 840 && Melee == .32f && Speed == .18f && Defense == 12, "kiln");
Check(Pride == .28f && Pierce == 14 && Taken == 1.15f && Defense == 12, "pride");
Check(GreedCrit == 20 && ManaPenalty == .2f && Reduced(150) == 97 && Reduced(1) == 1, "greed");
Check(Reduced(0) == 0 && Reduced(100) == 65 && Reduced(200) == 130, "shield");
Check(!ReleaseWave(.54f, -6) && !ReleaseWave(.55f, -3) && !ReleaseWave(.9f, 6), "wave gates");
Check(ReleaseWave(.55f, -4) && ReleaseWave(.8f, -6), "limiter");
Check(Threat(true, 3, false) && Threat(true, 0, false), "boss");
Check(!Threat(false, 3, true) && !Threat(false, 0, false) && Threat(false, 2, true), "town and walls");
int ticks = 0, life = 20;
for (int i = 1; i <= 330; i++)
{
    ticks = Hunger(ticks, true);
    life = Drain(life, ticks);
    Check(life == (i < 210 ? 20 : i < 270 ? 12 : i < 330 ? 4 : 1), "hunger cadence");
}
Check(Gluttony == .12f && Hunger(329, false) == 0 && Drain(8, Hunger(209, false)) == 8, "clear");
Check(Drain(0, 210) == 0 && Drain(1, 270) == 1, "no death or resurrection");
Check(Faces == 5 && CriticalDamage == .25f && Tempo == .18f && Flight == .2f &&
    ArmorPierce == 15 && Guard == .15f, "dice");
foreach (var (width, height) in new[] { (240, 105), (156, 81), (54, 33) })
{
    FoundryWorld.Bounds = new Rectangle(10, 20, width, height);
    FoundryPlan layout = new(FoundryWorld.Bounds);
    var grid = FracturedRefrain.Common.Hardmode.Foundry.Main.tile;
    for (int x = 0; x < grid.GetLength(0); x++)
    for (int y = 0; y < grid.GetLength(1); y++) grid[x,y] = new Tile();
    if (width == 54) {
        Point pump = layout.Node(StationKind.Pump);
        Tile end = grid[pump.X-1, pump.Y+1];
        for (int d = 1; d <= 8; d++) {
            Tile stair = grid[10+36+d,20+21+d];
            stair.ResetToType(TileID.Platforms);
            stair.Slope = SlopeType.SlopeDownRight;
        }
        end.TileColor = 1;
        layout.TrimLegacyStair();
        Check(end.HasTile, "preserve remodeled stairs");
        end.TileColor = 0;
        layout.TrimLegacyStair();
        Check(!end.HasTile, "free original pump corner");
    }
    List<(StationKind kind, Point point, int floor)> stations = new();
    foreach (StationKind kind in Enum.GetValues<StationKind>())
        stations.Add((kind, layout.Node(kind), kind == StationKind.Lift ? 0 : kind == StationKind.Freight ? 2 : -1));
    stations.Add((StationKind.Lift, layout.Landing(1), 1));
    Check(stations.Count == 16 && layout.Landing(1).Y == 20 + FoundryPlan.Deck(width) - 2, "landing");
    foreach (var (kind, point, floor) in stations)
    {
        if (floor != 1) {
            grid[point.X,point.Y].ResetToType(100);
            grid[point.X,point.Y].TileFrameX = (short)(18 * (int)kind);
        }
        FoundryStation.Place(point, kind, true);
    }
    foreach (var (kind, point, floor) in stations)
    for (int x = -2; x <= 2; x++)
    for (int y = -2; y <= 2; y++)
    {
        bool ok = FoundryStation.Resolve(kind, point.X+x, point.Y+y, out int dest);
        Check(ok == (Math.Abs(x) <= 1 && Math.Abs(y) <= 1), "3x3 station");
        if (ok && floor >= 0) Check(dest != floor && (floor == y+1 || dest == y+1), "direct lift");
    }
    var desk = layout.Node(StationKind.Desk);
    grid[desk.X,desk.Y].HasTile = false;
    Check(!FoundryStation.Resolve(StationKind.Desk, desk.X+1, desk.Y, out _), "missing center");
}
var receipts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
var character = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
for (int item = 0; item < 3; item++) {
    int mask = 1 << item;
    int offered = Missing(receipts, "A", mask);
    Check(!Deliver(character, "world/A", item, () => false), "full bag");
    Check(!Accept(ref offered, item, false) && Missing(receipts, "A", mask) == mask, "no premature receipt");
    offered = 0;
    Check(!Accept(ref offered, item, true), "disconnected offer");
    offered = Missing(receipts, "A", mask);
    Check(Deliver(character, "world/A", item, () => true), "retry after reconnect");
    character = new HashSet<string>(character, StringComparer.OrdinalIgnoreCase);
    Check(!Deliver(character, "world/a", item, () => throw new Exception("duplicate")), "lost ack");
    Check(Accept(ref offered, item, true) && !Accept(ref offered, item, true), "ack once");
    receipts.Add(Key("A", item));
    receipts = new HashSet<string>(receipts, StringComparer.OrdinalIgnoreCase);
    Check(Missing(receipts, "a", mask) == 0 && Missing(receipts, "B", mask) == mask, "personal");
    Check(Deliver(character, "other/A", item, () => true), "different world");
}
Check(Deliver(character, "world/B", 1, () => true) && !Deliver(character, "world/B", 2, () => false)
    && Missing(character, "world/B", 6) == 4 && Deliver(character, "world/B", 2, () => true)
    && Missing(character, "world/B", 6) == 0, "one free slot for two samples");
Check(Recruiting(false, false) && !Recruiting(true, false) && Recruiting(true, true), "shifts");
Check(ThreatRadius == 192 && ConfirmMove(true, true, 99, 100) && !ConfirmMove(true, true, 100, 100)
    && !ConfirmMove(false, true, 99, 100) && !ConfirmMove(true, false, 99, 100), "station");
for (int index = 0; index < 4; index++)
for (byte current = 0; current < 4; current++) {
    int token = 32752 + index * 4 + current;
    byte next = (byte)((current + 1) % 4);
    Check(MatchesRefit(next, 9, token, index, current) && !MatchesRefit(current, 0, token, index, current)
        && !MatchesRefit(next, 10, token, index, current) && !MatchesRefit(next, 0, token ^ 4, index, current)
        && !MatchesRefit(next, 0, token ^ 1, index, current) && !MatchesRefit(next, 0, token & 15, index, current)
        && !MatchesRefit(4, 0, token, index, current), "refit token");
}
Console.WriteLine("Foundry rules, workshop, transit and refit checks OK");
""")
    run(["dotnet", "run", "--project", str(work / "Tests.csproj")], check=True)
