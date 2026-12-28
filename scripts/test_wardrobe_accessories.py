"""Run accessory balance rules and check their tML integration points offline."""
from pathlib import Path
from shutil import copyfile
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
wardrobe = root / "Common/Hardmode/Wardrobe"
movement = (wardrobe / "WardrobeMovement.cs").read_text(encoding="utf8")
effects = (wardrobe / "WardrobeAccessories.cs").read_text(encoding="utf8")
player = (wardrobe / "WardrobePlayer.cs").read_text(encoding="utf8")

for token in ("Player.dashDelay < 0", "dashing && !nativeDash", "Player.dashType != 0",
              "downInput && ReturnTo(returnPoint)", "checkPath: lethal", "i <= steps",
              "Collision.SolidCollision(at", "Collision.LavaCollision(at", "WallID.LihzahrdBrickUnsafe",
              "CombinedHooks.CanBeTeleportedTo", "MessageID.TeleportEntity", "MessageID.PlayerLifeMana",
              "history[next]", "new Snapshot[30]", "Math.Min(100, saved.Life)", "pageDelay = 7200",
              "Player.HasBuff<SpentPage>()", "Main.buffNoSave[Type] = false", "Main.persistentBuff[Type] = true",
              "NurseCannotRemoveDebuff[Type] = true", "SetImmuneTimeForAllTypes(90)", "ScriptedLife",
              "ResolvingLethalRecoil", "Player.velocity.Y = .001f * gravity"):
    assert token in movement, token
assert "wingTime =" not in movement and "RefreshMovementAbilities" not in movement
assert "if (CanSpendShield) BreakShield();" in player
assert player.index("FoundryRules.Reduced(hit.Damage)") < player.index("AbsorbHeart(ref hit)")
for token in ("heartDelay = 1800", "heartRegen = 180", "hit.Cancelled = true", "Player.statLifeMax2 += 25",
              "honeyPulse = 1200", "BuffID.Honey, 360", "target == null ? 10 : 150", "i < 3",
              "Fire(target, point, 55, Shot.Frost)", "Player.wingTimeMax * 1.18f"):
    assert token in effects, token

# Execute the production landing and absorption methods with just terrain and
# engine callbacks substituted. Keep hook ordering tied to the live call sites.
assert "bool landed = CheckLanding();" in movement.split("void PostUpdateRunSpeeds()")[1].split("void PreUpdateMovement()")[0]
assert "SettleReturn();" in movement.split("Player.Teleport(position,")[1].split("return true;")[0]
assert player.split("void ModifyHurt(")[1].split("{", 1)[1].strip().startswith("pendingHeart = null;")
assert player.index("if (heartHit) TriggerHeart();") < player.index("if (CanSpendShield) BreakShield();")
landing = movement[movement.index("    private bool CheckLanding"):movement.index("    public override void PreUpdateMovement")]
heart = effects[effects.index("    private void AbsorbHeart"):effects.index("        for (int i = 0; i < 12;")] + "    }"
claim = player[player.index("        bool heartHit ="):player.index("        if (Main.netMode", player.index("        bool heartHit ="))]
commit = player[player.index("        if (heartHit)"):player.index("        if (Set == Suit.Heavy) AddPressure(true);")]
guard = player[player.index("        if (CanSpendShield) BreakShield();"):player.index("    public override void PostHurt")]

with TemporaryDirectory() as tmp:
    work = Path(tmp)
    copyfile(wardrobe / "AccessoryRules.cs", work / "AccessoryRules.cs")
    (work / "Checks.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""")
    (work / "Program.cs").write_text("""
using System;
using System.Numerics;
using FracturedRefrain.Common.Hardmode.Wardrobe;
using static FracturedRefrain.Common.Hardmode.Wardrobe.AccessoryRules;
static void Check(bool pass, string label) { if (!pass) throw new Exception(label); }

Check(FilmCooldown == 108 && FilmWindow == 60 && Steps == 90, "movement durations");
for (int d = 0; d <= 1200; ++d)
    Check(PathSteps(d) >= 1 && d <= 4 * PathSteps(d), "path spacing");
Check(LadderRange == 256 && HoneyRange == 384 && SkyRange == 576, "tile ranges");
foreach (int r in new[]{LadderRange, HoneyRange, SkyRange})
    Check(InRange(r*r, r) && !InRange(r*r + 1, r), "inclusive boundary");
Check(Protection(true, false) == .04f && Protection(false, false) == 0, "solo");
Check(Protection(true, true) == .09f && Protection(false, true) == .09f, "no stacking");
AirJumps a = default, b = default;
Check(a.Spend(true, false) && !a.Spend(true, false), "solo jump");
Check(a.Spend(true, true) && b.Spend(false, true), "independent shared jumps");
for (int i = 0; i < 200; ++i)
    Check(!a.Spend(i%2 == 0, i%3 == 0) && !b.Spend(false, true), "swap or rejoin");
a = default;
Check(a.Spend(true, true) && a.Spend(true, true) && !a.Spend(true, true), "landing");
Check(!CanAbsorb(175,500,0) && CanAbsorb(174,500,0) && !CanAbsorb(1,500,1), "heart threshold");
Check(RemainingDamage(1)==0 && RemainingDamage(110)==0 && RemainingDamage(111)==1, "single hit");
Check(Braked(-4,2) && Braked(5,0) && !Braked(0,0) && !Braked(-5,-5), "flywheel");
foreach (int gravity in new[]{1,-1})
{
    var h = new Harness();
    h.Player.gravDir = gravity;
    Array.Clear(Main.tile);
    h.Player.position = new Vector2(160, gravity > 0 ? 160 - h.Player.height : 176);
    h.airSteps = 17;
    h.airJumps.Spend(true,true);
    h.airJumps.Spend(true,true);
    int wings = 7;
    bool extraJump = false;
    for (int i=0; i<100; i++)
    {
        h.Player.sliding = true;
        h.SettleReturn();
        // Player.Update checks these predicates before the next movement hook.
        if (h.Player.velocity.Y == 0 || h.Player.sliding)
        {
            extraJump = true;
            if (i%2 == 0) wings = 180;
        }
        Check(h.Player.velocity.Y * gravity > 0 && !extraJump && wings == 7, "air return");
        Check(!h.CheckLanding() && h.airSteps == 17 && !h.airJumps.Spend(true,true), "no air refill");
        h.Player.velocity.Y = 0;
        Check(!h.CheckLanding() && h.airSteps == 17, "unsupported pause");
    }
    Main.tile[10,10] = new Tile();
    h.SettleReturn();
    Check(h.Player.velocity.Y == 0 && h.airSteps == Steps, "return onto surface");
    for (int i=0; i<10; i++)
    {
        h.Player.velocity.Y = 0;
        Check(h.CheckLanding(), "support before auto jump");
        h.Player.velocity.Y = -5 * gravity;
        Check(!h.CheckLanding() && h.airSteps == Steps, "automatic takeoff");
        Check(h.airJumps.Spend(true,true) && h.airJumps.Spend(true,true), "both jumps restored");
        h.airSteps = 0;
    }
    Main.tile[10,10] = new Tile(TileType: 1);
    h.Player.velocity.Y = 0;
    Check(h.CheckLanding() == (gravity > 0), "one-way platform");
    h.Player.controlDown = true;
    Check(!h.CheckLanding(), "drop through platform");
    h.Player.controlDown = false;
    Main.tile[10,10] = new Tile(IsHalfBlock: true);
    if (gravity > 0) h.Player.position.Y += 8;
    Check(h.CheckLanding(), "half block");

    foreach (bool left in new[]{true,false})
    {
        Array.Clear(Main.tile);
        SlopeType slope = gravity > 0
            ? (left ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight)
            : (left ? SlopeType.SlopeUpLeft : SlopeType.SlopeUpRight);
        for (int k = -2; k <= 2; k++)
            Main.tile[10 + (left ? k : -k),10 + k * gravity] = new Tile(Slope: slope);
        h.airJumps = default;
        Check(h.airJumps.Spend(true,true) && h.airJumps.Spend(true,true), "exhaust jumps before slope");
        h.airSteps = 0;
        for (float offset = 1.25f; offset < 16; offset += 1.5f)
        {
            // The uphill corner touches the diagonal, the other spans neighboring tiles.
            float x = left ? 160 + offset : 176 - offset - h.Player.width;
            float y = gravity > 0 ? 160 + offset - h.Player.height : 176 - offset;
            h.Player.position = new Vector2(x, y - gravity * .125f);
            h.Player.velocity.Y = 0;
            Check(!h.CheckLanding() && !h.airJumps.Spend(true,true) && h.airSteps == 0, "above slope");
            h.SettleReturn();
            Check(h.Player.velocity.Y * gravity > 0 && h.airSteps == 0, "return above slope");
            h.Player.position.Y = y;
            h.Player.velocity.Y = 0;
            Check(h.CheckLanding() && h.airSteps == Steps, "slope before held auto jump");
            h.Player.velocity.Y = -5 * gravity;
            Check(!h.CheckLanding() && h.airJumps.Spend(true,true) && h.airJumps.Spend(true,true)
                && !h.airJumps.Spend(true,true), "slope takeoff restores both jumps once");
            h.airSteps = 0;
        }
        h.Player.velocity.Y = 0;
        Main.tile[10,10] = new Tile(Slope: slope, HasUnactuatedTile: false);
        Check(!h.CheckLanding(), "actuated slope");
        Main.tile[10,10] = new Tile(Slope: slope, TileType: 1);
        Check(h.CheckLanding() == (gravity > 0), "platform slope");
        h.Player.stairFall = true;
        Check(!h.CheckLanding(), "drop through stairs");
        h.Player.stairFall = false;
    }
}

// Replay SlopeCollision with float operations in engine order, including the
// first rounding of position + height before applying the Y correction.
Main.tile = new Tile[800,2100];
int rounded = 0;
bool crossedRow = false, doubledSpacing = false;
foreach (int power in new[]{4096,8192,16384,32768})
foreach (int row in new[]{power/16-1,power/16,power/16+1})
foreach (int gravity in new[]{1,-1})
foreach (bool left in new[]{true,false})
{
    var h = new Harness();
    h.Player.gravDir = gravity;
    SlopeType slope = gravity > 0
        ? (left ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight)
        : (left ? SlopeType.SlopeUpLeft : SlopeType.SlopeUpRight);
    foreach (var (col,offset) in new[]{(750,8.0009765625f),(128,15.999755859375f),
                                       (128,15.99853515625f),(128,15.749755859375f)})
    {
        float x = left ? col*16 + offset : (col+1)*16 - offset - h.Player.width;
        float dx = left ? x - col*16 : (col+1)*16 - (x + h.Player.width);
        float top = row * 16;
        float surface = gravity > 0 ? top + dx : top + 16 - dx;
        float incoming = gravity > 0 ? top - h.Player.height + (dx + .4f) : surface - .4f;
        bool reported = power == 8192 && row == 512 && col == 750 && gravity == 1 && left;
        if (reported) incoming = 8158.39990234375f;
        float dy = gravity > 0 ? top - (incoming + h.Player.height) + dx : top + 16 - incoming - dx;
        float corrected = incoming + dy;
        float edge = gravity > 0 ? corrected + h.Player.height : corrected;
        if (reported)
            Check(x == 12008.0009765625f && dy == -.3994140625f && corrected == 8158.00048828125f
                  && edge == 8200 && edge != surface, "reported slope rounding");
        if (edge != surface) rounded++;
        crossedRow |= gravity > 0 && edge == power && surface < power;
        doubledSpacing |= surface < power && Math.Abs(edge-surface) == MathF.BitIncrement(power)-power;

        Main.tile[col,row] = new Tile(Slope: slope);
        h.Player.position = new Vector2(x,corrected);
        h.Player.velocity.Y = 0;
        Check(h.CheckLanding() && h.airSteps == Steps, $"corrected slope {col} {row} {gravity} {left} {offset}");
        h.Player.velocity.Y = -gravity * 5;
        Check(!h.CheckLanding() && h.airJumps.Spend(true,true) && h.airJumps.Spend(true,true), "held jump");
        h.airSteps = 0;
        if (edge != surface)
        {
            h.SettleReturn();
            Check(h.Player.velocity.Y != 0 && h.airSteps == 0 && !h.airJumps.Spend(true,true),
                  "return cannot use rounding tolerance");
        }
        float spacing = MathF.BitIncrement(top+16) - (top+16);
        h.Player.position.Y = corrected - gravity * 4 * spacing;
        h.Player.velocity.Y = 0;
        Check(!h.CheckLanding() && h.airSteps == 0, "outside slope precision");
        h.SettleReturn();
        Check(h.Player.velocity.Y != 0 && !h.airJumps.Spend(true,true), "no air refill near seam");
        Main.tile[col,row] = default;
    }
    Main.tile[750,row] = new Tile();
    h.Player.position = new Vector2(12008, gravity > 0
        ? MathF.BitDecrement(row*16) - h.Player.height : MathF.BitIncrement((row+1)*16));
    h.Player.velocity.Y = 0;
    Check(!h.CheckLanding(), "no tolerance on flat surface");
    Main.tile[750,row] = default;
}
Check(rounded > 1 && crossedRow && doubledSpacing, "precision cases exercised");

var shield = new Harness();
Check(shield.Hit(110,false) == 0 && shield.heartDelay == 1800 && shield.heartRegen == 180
      && shield.guardBreaks == 0, "full absorb skips OnHurt");
var retry = new Harness();
retry.Hit(160,true);
Check(retry.Hit(100,false) == 0 && retry.heartDelay == 1800 && retry.guardBreaks == 0,
      "next hit can still be fully absorbed after dodge");
var partial = new Harness();
Check(partial.Hit(160,true) == 50 && partial.heartDelay == 0 && partial.heartRegen == 0
      && partial.guardBreaks == 0, "brain dodge after reduction");
Check(partial.Hit(50,false,false) == 50 && partial.heartDelay == 0 && partial.guardBreaks == 1,
      "next hit with heart inactive");
Check(partial.Hit(160,false) == 50 && partial.heartDelay == 1800 && partial.heartRegen == 180
      && partial.guardBreaks == 2, "partial hit commits once alongside guard");
Console.WriteLine("OK: wardrobe accessory rules");

enum SlopeType { Solid, SlopeDownLeft, SlopeDownRight, SlopeUpLeft, SlopeUpRight }
record struct Tile(SlopeType Slope = SlopeType.Solid, bool HasUnactuatedTile = true,
    int TileType = 0, bool IsHalfBlock = false, int TileFrameY = 0)
{
    public Tile() : this(SlopeType.Solid) {}
    public bool TopSlope => Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight;
    public bool BottomSlope => Slope is SlopeType.SlopeUpLeft or SlopeType.SlopeUpRight;
}
class Main
{
    public static Tile[,] tile = new Tile[24,24];
    public static bool[] tileSolid = {true,false}, tileSolidTop = {false,true};
}
class WorldGen
{
    public static bool InWorld(int x, int y, int pad) => x>=pad && y>=pad && x<Main.tile.GetLength(0)-pad && y<Main.tile.GetLength(1)-pad;
}
class Player
{
    public Vector2 position = Vector2.Zero, velocity;
    public float gravDir;
    public int width = 20, height = 42, immuneTime;
    public bool controlDown = false, stairFall, sliding, longInvince = false, immune;
    public int[] hurtCooldowns = new int[5];
    public struct HurtInfo
    {
        public object DamageSource;
        public int Damage, CooldownCounter;
        public bool Cancelled, PvP;
    }
}
class ImmunityCooldownID { public const int General = -1; }
class Harness
{
    public Player Player = new();
    public AirJumps airJumps;
    public int airSteps, heartDelay, heartRegen, guardBreaks;
    public bool falling;
    object pendingHeart;
    public int Hit(int damage, bool dodge, bool equipped=true)
    {
        pendingHeart = null;
        var info = new Player.HurtInfo { DamageSource = new object(), Damage = damage,
            CooldownCounter = -1, PvP = false };
        if (equipped && CanAbsorb(150,525,heartDelay)) AbsorbHeart(ref info);
        if (info.Cancelled) return 0;
        if (!dodge) OnHurt(info);
        return info.Damage;
    }
    bool CanSpendShield => true;
    void BreakShield() => guardBreaks++;
    void OnHurt(Player.HurtInfo info)
    {
""" + claim + commit + guard + landing.replace("private ", "public ") + heart + "\n}\n")
    run(["dotnet", "run", "--project", str(work)], check=True)
