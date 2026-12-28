"""Exercise the three polearms offline, with input, terrain and jet creation stubbed."""
from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]
weapons = root / "Content/Items/Weapons"
shots = root / "Content/Projectiles"
press = (weapons / "SeventhPress.cs").read_text(encoding="utf8")
trial = (weapons / "TrialHalberd.cs").read_text(encoding="utf8")
stroke = (shots / "SeventhPressSwing.cs").read_text(encoding="utf8")
needle = (shots / "EbbNeedleThrust.cs").read_text(encoding="utf8")
steam = (shots / "SeventhPressSteam.cs").read_text(encoding="utf8")
item = (weapons / "EbbNeedle.cs").read_text(encoding="utf8")
assert "Item.damage = 100;" in item and "Item.knockBack = 3f;" in item
assert "Item.useTime = Item.useAnimation = EbbNeedleThrust.Duration;" in item
assert "Projectile.ContinuouslyUpdateDamageStats = true;" in needle
assert all(f"Projectile.{field} =" not in needle for field in
           ("originalDamage", "OriginalCritChance", "OriginalArmorPenetration"))
for source, model, damage in ((press, "SeventhPress", 340), (trial, "TrialHalberd", 270)):
    assert f"Item.damage = {damage};" in source
    assert f"Item.shoot = ModContent.ProjectileType<{model}Swing>();" in source
    assert f"ownedProjectileCounts[ModContent.ProjectileType<{model}Swing>()] == 0" in press
    assert "AddTile(TileID.MythrilAnvil)" in source
    assert "AddIngredient<InfernalSteel>(6)" in source
assert "AddIngredient(ItemID.HallowedBar, 8)" in trial and "Condition.DownedMechBossAny" in trial
assert "ServicePart" not in trial and "OverloadCore" not in trial
assert "AddIngredient<ServicePart>(4)" in press and "AddIngredient<OverloadCore>()" in press
assert "Press().AddIngredient<TrialHalberd>().Register()" in press
assert "Press().AddIngredient<InfernalSteel>(6).Register()" in press

# Compile the production state, damage window and AI. Replace only the game environment.
def method(signature, source=stroke):
    start = source.index(signature)
    return source[start:source.index("\n    }", start) + 6]


state = stroke[stroke.index("    private const int Full"):stroke.index("    public override string")]
damage_window = stroke[stroke.index("    public override bool? CanDamage"):stroke.index("    private bool InputBlocked")]
ai = method("public override void AI()")
pose_and_hits = stroke[stroke.index("    private void FindLanding()"):stroke.rindex("}")]
variant = (shots / "TrialHalberdSwing.cs").read_text(encoding="utf8").split(";", 1)[1]
thrust = (needle[needle.index("    internal const int Duration"):needle.index("    public override string")]
          + needle[needle.index("    public override bool? CanDamage"):needle.index("    private bool InputBlocked")]
          + method("public override void AI()", needle)
          + needle[needle.index("    private float Extension"):needle.index("    private bool CanSlide")]
          + method("private void Slide()", needle)
          + method("private void StopSlide()", needle))
vent = (steam[steam.index("    private const int Life"):steam.index("    public override void SetStaticDefaults")]
        + steam[steam.index("    public override bool? CanDamage"):steam.index("        if (Main.netMode")] + "    }\n"
        + steam[steam.index("    private float ClearHeight"):steam.index("    public override bool PreDraw")])
with TemporaryDirectory() as folder:
    work = Path(folder)
    (work / "Stroke.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>""", encoding="utf8")
    (work / "Program.cs").write_text("""
using System;
using System.Numerics;
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
static Rectangle Box(int x, int y, int half = 4) => new(x - half, y - half, 2 * half, 2 * half);
Player owner = Main.player[0];
var body = new NPC { whoAmI = 4, realLife = 3 };
var tail = new NPC { whoAmI = 5, realLife = 3 };
foreach (bool trial in new[] { false, true })
{
    SeventhPressSwing NewStroke() => trial ? new TrialHalberdSwing() : new SeventhPressSwing();
    Type weapon = trial ? typeof(TrialHalberd) : typeof(SeventhPress);
    Type other = trial ? typeof(SeventhPress) : typeof(TrialHalberd);
    foreach (int hold in new[] { 0, 7, 13, 14, 65 })
    {
        owner.HeldItem.type = weapon;
        var swing = NewStroke();
        var shot = swing.Projectile;
        shot.damage = trial ? 270 : 340;
        PlayerInput.Triggers.Current.MouseLeft = true;
        Main.MouseWorld = Vector2.UnitX * 100;
        for (int tick = 1; tick <= hold; tick++)
        {
            shot.netUpdate = false;
            swing.AI();
            Check(shot.ai[1] == Math.Min(tick, 14) && swing.CanDamage() == false, "charge");
            Check(shot.netUpdate == (tick == 7 || tick == 14), "piston sync");
        }
        Main.MouseWorld = -Vector2.UnitX * 100;
        shot.netUpdate = false;
        PlayerInput.Triggers.Current.MouseLeft = false;
        bool heavy = hold >= 14;
        int end = heavy ? 18 : 14;
        for (int frame = 1; frame <= end; frame++)
        {
            swing.AI();
            if (frame == 1) Check(shot.netUpdate, "release sync");
            Check(shot.ai[0] == (heavy ? 1 : -1) && shot.ai[2] == frame, "lock and release");
            Check(shot.killed == (frame == end), "recovery");
            bool lift = trial && heavy && frame >= 10 && frame <= 15;
            Check((swing.CanDamage() is null) == ((frame >= 2 && frame <= 8) || lift), "damage window");
            if (frame == 10)
            {
                Check((swing.CanHitNPC(tail) is null) == lift, "fresh hit only on lift");
                if (lift)
                {
                    var hit = new NPC.HitModifiers { SourceDamage = shot.damage };
                    swing.ModifyHitNPC(new NPC(), ref hit);
                    Check(hit.SourceDamage == 405, "return damage");
                }
            }
            if (frame == 8)
            {
                var hit = new NPC.HitModifiers { SourceDamage = shot.damage };
                swing.ModifyHitNPC(new NPC(), ref hit);
                Check(hit.SourceDamage == (heavy ? (trial ? 810 : 1020) : shot.damage), "head damage");
                Check(hit.HitDirectionOverride == shot.ai[0], "hit direction");
                swing.OnHitNPC(body, default, shot.damage);
                Check(swing.CanHitNPC(tail) == false, "shared life only once on downswing");
            }
            Check(shot.jetDamage == (!trial && heavy && frame >= 8 ? 850 : 0), "single jet");
        }
    }
    foreach (int frame in new[] { 0, 7 })
    foreach (bool mine in new[] { true, false })
    {
        Main.myPlayer = mine ? 0 : 1;
        var swing = NewStroke();
        var shot = swing.Projectile;
        shot.ai[1] = 14;
        shot.ai[2] = frame;
        owner.HeldItem.type = other;
        swing.AI();
        Check(shot.killed == mine && swing.CanDamage() == false && shot.ai[2] == frame, "swap");
        if (!mine)
        {
            owner.HeldItem.type = weapon;
            swing.AI();
            Check(shot.ai[2] == (frame == 0 ? 0 : 8), "late equipment sync");
        }
        Check(shot.jetDamage == 0, "no jet on swap or remote impact");
    }
    Main.myPlayer = 0;
    foreach (int facing in new[] { 1, -1 })
    foreach (int gravity in new[] { 1, -1 })
    {
        var swing = NewStroke();
        owner.gravDir = gravity;
        swing.Projectile.ai = new float[] { facing, 14, 8 };
        Vector2 below = new(facing * 320, gravity * 160);
        Check(swing.Landing() == below && swing.CheckPose(), "airborne heel contact and overhead reach");
        Rectangle low = Box(facing * 320, gravity * 152);
        Check(swing.Colliding(default, low) == true, "airborne low impact");
        if (trial)
        {
            swing.Projectile.ai[2] = 10;
            Check(swing.Colliding(default, low) == true, "lift starts from low impact");
        }
        else
        {
            var jet = new SeventhPressSteam();
            jet.Projectile.Center = below;
            jet.Projectile.ai = new float[] { -gravity, 12, facing };
            jet.AI();
            Check(jet.Colliding(default, low) == true, "steam at low impact");
            Check(jet.Colliding(default, Box(facing * 320, 0)) == true, "steam at player height");
            Check(jet.Colliding(default, Box(facing * 12, 0)) == true, "steam at close range");
            jet.OnHitNPC(body, default, 850);
            Check(jet.CanHitNPC(tail) == false, "shared life only once across jets");
        }
        Collision.Wall = 148;
        Check(swing.Landing() == Vector2.Zero && swing.Colliding(default, low) == false, "wall blocks low impact");
        Collision.Wall = 1000;
        Collision.Ceiling = 70;
        Check(swing.Landing() == new Vector2(facing * 320, gravity * 70), "raise heel to clear ledge");
        Collision.Ceiling = 1000;

        // Stand on either side of tile (20,1), with feet against its upper or lower face.
        Main.tile.ground = new Tile(1);
        swing.Projectile.Center = new(320 - facing * 320, gravity > 0 ? -5 : 52);
        swing.Projectile.ai[2] = 8;
        Check(swing.Landing() == new Vector2(320, gravity > 0 ? 14 : 33) && swing.CheckPose(),
            "heel stops at floor");
        Check(swing.Colliding(default, Box(320, gravity > 0 ? 10 : 37)) == true, "grounded low impact");
        Main.tile.ground = default;

        swing.Projectile.Center = Vector2.Zero;
        swing.Projectile.ai[1] = 0;
        Check(swing.Colliding(default, Box(facing * 180, gravity * 324)) == true, "low tap");
    }
    owner.gravDir = 1;
}
foreach (var (tile, x, y) in new[] {
    (new Tile(1, true), 320, 22), (new Tile(1, false, SlopeType.SlopeDownRight), 323, 27),
    (new Tile(1, false, SlopeType.SlopeDownLeft), 320, 14), (new Tile(2), 320, 14) })
{
    Main.tile.ground = tile;
    var swing = new SeventhPressSwing();
    swing.Projectile.Center = new Vector2(x - 320, 8);
    var jet = new SeventhPressSteam();
    jet.Projectile.ai = new float[] { -1, 13, 1 };
    jet.Projectile.Center = swing.Landing();
    Check(jet.Projectile.Center == new Vector2(x, y), $"surface contact {tile} at {jet.Projectile.Center}");
    Check(jet.HeightAt(0) == 448 && jet.HeightAt(-1) == 448, "vent in empty part of tile");
    Check((jet.HeightAt(1) == 0) == (tile.Slope == SlopeType.SlopeDownRight), "solid face blocks steam");
    if (tile.IsHalfBlock) Check(!SeventhPressSwing.ClearPath(new(320, y), new(320, 28)), "half block floor");
}
Main.tile.ground = default;
foreach (int sign in new[] { 1, -1 })
{
    var jet = new SeventhPressSteam();
    jet.Projectile.ai = new float[] { -sign, 1, sign };
    Check(jet.HeightAt(0) > 0 && jet.HeightAt(1) == 0, "first vent");
    jet.Projectile.ai[1] = 13;
    Check(jet.HeightAt(-7) == 448 && jet.HeightAt(4) == 448, "full steam");
    Collision.Wall = 100;
    Check(jet.HeightAt(3) == 0 && jet.HeightAt(2) == 448, "steam blocked sideways");
    Collision.Ceiling = 120;
    Check(jet.HeightAt(0) is > 119 and <= 120, "low ceiling");
    Collision.Wall = Collision.Ceiling = 1000;
}
foreach (bool held in new[] { false, true })
foreach (bool tide in new[] { false, true })
{
    owner.position = Vector2.Zero;
    var thrust = new EbbNeedleThrust();
    var shot = thrust.Projectile;
    shot.ai[0] = 0;
    PlayerInput.Triggers.Current.MouseLeft = held;
    Main.MouseWorld = Vector2.UnitX;
    if (held)
        for (int i = 0; i < 2; i++)
        {
            thrust.AI();
            Check(shot.ai[0] == 0 && thrust.CanDamage() == false, "aim");
        }
    for (int frame = 1; frame <= 8; frame++)
    {
        if (frame == 8 && !held) PlayerInput.Triggers.Current.MouseLeft = true;
        thrust.AI();
        Check(shot.ai[0] == frame && shot.velocity == Vector2.UnitX, "locked thrust");
        Check((thrust.CanDamage() is null) == (frame >= 2 && frame <= (tide ? 5 : 3)), "tide window");
        if (frame == 1) Check(shot.netUpdate, "first thrust sync");
        if (frame == 2)
        {
            shot.netUpdate = false;
            body.Hitbox = tide ? Box(320, 86) : Box(112, 6);
            Check(thrust.Colliding(default, body.Hitbox) == true, "outer or inner hit");
            thrust.OnHitNPC(body, default, 100);
            Check(shot.netUpdate == tide && shot.ai[1] == (tide ? 1 : 0), "only outer hit grants tide");
            Main.MouseWorld = -Vector2.UnitX;
        }
        if (frame is 2 or 3 || (tide && frame == 4)) Check(thrust.Reach == 384, "needle reach");
        if (frame == 3) Check(thrust.CanHitNPC(tail) == false, "no duplicate segment hit");
        if (frame == 4)
        {
            Check(thrust.CanHitNPC(tail) is null, "return immunity");
            if (tide)
            {
                tail.Hitbox = Box(112, 6);
                Check(thrust.Colliding(default, tail.Hitbox) == true, "return reaches near targets");
                thrust.OnHitNPC(tail, default, 100);
            }
        }
        if (frame == 5 && tide) Check(thrust.CanHitNPC(body) == false, "one return");
    }
    shot.netUpdate = false;
    thrust.AI();
    if (held)
    {
        Check(shot.ai[0] == 1 && shot.ai[1] == 0 && !shot.netUpdate && shot.velocity == -Vector2.UnitX,
            "retarget repeat");
        Check(thrust.CanHitNPC(body) is null && owner.position == Vector2.Zero, "no automatic slide");
        Collision.Wall = 148;
        PlayerInput.Triggers.Current.MouseLeft = false;
        thrust.AI();
        Check(shot.netUpdate && shot.velocity == -Vector2.UnitX, "repeat sync survives release before impact");
        Check(thrust.Reach is > 140 and <= 148, "clip needle");
        Check(thrust.Colliding(default, Box(-180, 46)) == false, "wall blocks side ray");
        body.Hitbox = Box(-138, 6);
        Check(thrust.Colliding(default, body.Hitbox) == true, "shortened thrust still hits");
        thrust.OnHitNPC(body, default, 100);
        Check(shot.ai[1] == 0, "wall never moves the reward band closer");
        Collision.Wall = 1000;
    }
    else if (tide)
    {
        for (int i = 0; i < 5; i++) thrust.AI();
        Check(shot.ai[2] == 8 && owner.position == new Vector2(-60, 0) && shot.killed, "late slide");
    }
    else Check(shot.killed && owner.position == Vector2.Zero, "no reward");
}
// Hold on a distant target for eight seconds. A regular repeat sends aim and tide together.
var flurry = new EbbNeedleThrust();
var combo = flurry.Projectile;
combo.ai[0] = 0;
PlayerInput.Triggers.Current.MouseLeft = true;
Main.MouseWorld = Vector2.UnitX;
flurry.AI();
flurry.AI();
int spam = 0;
for (int strike = 0; strike < 60; strike++)
for (int frame = 1; frame <= 8; frame++)
{
    combo.netUpdate = false;
    flurry.AI();
    Check(combo.ai[0] == frame && !combo.killed, "continuous eight-frame cadence");
    bool sendAim = frame == (strike == 0 ? 1 : 2);
    Check(combo.netUpdate == sendAim, "first thrust or repeat aim sync");
    // On the final stroke the target enters the fan one frame late.
    bool hit = frame == (strike == 59 ? 3 : 2);
    if (hit)
    {
        body.Hitbox = Box(320, 6);
        Check(flurry.CanHitNPC(body) is null && flurry.Colliding(default, body.Hitbox) == true, "repeat hit");
        flurry.OnHitNPC(body, default, 100);
        Check(combo.ai[1] == 1 && combo.netUpdate, "sync tide even on late hit");
    }
    Check(combo.netUpdate == (sendAim || hit), "no extra flurry sync");
    spam = Math.Max(0, spam - 1) + (combo.netUpdate ? 5 : 0);
    Check(spam < 60, "sustained flurry hits projectile sync limit");
}
foreach (int facing in new[] { 1, -1 })
{
    owner.position = Vector2.Zero;
    owner.direction = facing;
    Main.MouseWorld = -Vector2.UnitY;
    PlayerInput.Triggers.Current.MouseLeft = false;
    var vertical = new EbbNeedleThrust();
    vertical.Projectile.ai[0] = 0;
    vertical.AI();
    vertical.AI();
    body.Hitbox = Box(0, -320);
    vertical.OnHitNPC(body, default, 100);
    vertical.AI();
    PlayerInput.Triggers.Current.MouseLeft = true;
    for (int step = 1; step <= 6; step++)
    {
        if (step > 1) owner.direction = -facing;
        vertical.AI();
        Check(owner.position == new Vector2(-10 * step * facing, 0), "vertical slide cannot reverse");
    }
}
foreach (int facing in new[] { 1, -1 })
foreach (int gravity in new[] { 1, -1 })
{
    owner.gravDir = gravity;
    Main.MouseWorld = Vector2.UnitX * facing;
    PlayerInput.Triggers.Current.MouseLeft = false;
    var thrust = new EbbNeedleThrust();
    var shot = thrust.Projectile;
    shot.ai[0] = 0;
    thrust.AI();
    thrust.AI();
    int y = 6 * gravity;
    Check(shot.Center == new Vector2(0, y), "thrust shifted toward feet");
    // Sweep tiny targets across the fan near its tips to detect gaps between rays.
    for (int dy = -90; dy <= 90; dy++)
        Check(thrust.Colliding(default, Box(360 * facing, y + dy, 1)) == true, "gap in fan");
    Check(thrust.Colliding(default, Box(360 * facing, y + 120)) == false, "outside fan");
    Check(thrust.Colliding(default, Box(400 * facing, y)) == false, "past tip");
    body.Hitbox = Box(154 * facing, y, 12);
    thrust.OnHitNPC(body, default, 100);
    Check(shot.ai[1] == 1, "wide enemy crossing gauge");
    thrust.AI();
    PlayerInput.Triggers.Current.MouseLeft = true;
    shot.netUpdate = false;
    owner.position = Vector2.Zero;
    thrust.AI();
    Check(shot.ai[1] == 2 && shot.ai[2] == 4 && shot.netUpdate && thrust.CanDamage() is null,
        "early slide preserves return");
    if (gravity < 0) Collision.Wall = 25;
    for (int i = 0; i < 6; i++) thrust.AI();
    Check(shot.killed && owner.position == new Vector2((gravity < 0 ? -24 : -60) * facing, 0),
        "mirrored slide and wall stop");
    Collision.Wall = 1000;
}
// At an angle to a wall the center ray can stop short of the gauge while a side ray still passes it.
owner.gravDir = 1;
Main.MouseWorld = new Vector2(4, 3);
PlayerInput.Triggers.Current.MouseLeft = false;
Collision.Wall = 120;
var angled = new EbbNeedleThrust();
angled.Projectile.ai[0] = 0;
angled.AI();
angled.AI();
Check(Math.Abs(angled.Projectile.Center.Y - 4.8f) < .01f && angled.Reach < 160, "angled thrust origin and clipping");
body.Hitbox = Box(110, 135);
Check(angled.Colliding(default, body.Hitbox) == true, "unblocked side ray");
angled.OnHitNPC(body, default, 100);
Check(angled.Projectile.ai[1] == 1, "unblocked side ray grants tide");
Collision.Wall = 1000;
Main.myPlayer = 1;
var remote = new EbbNeedleThrust();
remote.Projectile.ai[0] = 0;
remote.Projectile.timeLeft = 23;
remote.AI();
Check(remote.Projectile.timeLeft == 23 && remote.Projectile.ai[0] == 0, "observer waits without renewing aim");
remote.Projectile.ai[0] = 1;
remote.Projectile.velocity = Vector2.UnitY;
remote.AI();
Check(remote.Projectile.Center == owner.MountedCenter && remote.Colliding(default, Box(0, 320)) == true,
    "vertical thrust follows synced direction without offset");
body.Hitbox = Box(0, 320);
remote.OnHitNPC(body, default, 100);
Check(remote.Projectile.ai[1] == 0 && !remote.Projectile.netUpdate, "only owner grants tide");
Main.myPlayer = 0;
Main.npc[7] = new NPC { whoAmI = 7, type = NPCID.EaterofWorldsHead };
Main.npc[8] = new NPC { whoAmI = 8, type = NPCID.EaterofWorldsBody, ai = { [1] = 7 } };
var eaterTail = new NPC { whoAmI = 9, type = NPCID.EaterofWorldsTail, ai = { [1] = 8 } };
var chain = new EbbNeedleThrust();
chain.OnHitNPC(eaterTail, default, 100);
Check(chain.CanHitNPC(Main.npc[7]) == false && chain.CanHitNPC(Main.npc[8]) == false,
    "one hit across Eater chain");
Console.WriteLine("OK: press timing, damage, swaps, low swings, jet ownership, slopes, half blocks, clipping, needle fan, repeat sync, return, slide and shared life");

class SeventhPress {}
class TrialHalberd : SeventhPress {}
class EbbNeedle {}
enum SlopeType { Flat, SlopeDownLeft, SlopeDownRight, SlopeUpLeft, SlopeUpRight }
record struct Tile(int TileType, bool IsHalfBlock = false, SlopeType Slope = SlopeType.Flat) {
    public bool HasUnactuatedTile => TileType > 0;
    public int TileFrameY => 0;
    public bool TopSlope => Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight;
    public bool BottomSlope => Slope is SlopeType.SlopeUpLeft or SlopeType.SlopeUpRight;
}
record struct Point(int X, int Y);
public record struct Rectangle(int X, int Y, int Width, int Height) {
    public int Left => X;
    public int Top => Y;
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public Vector2 TopLeft() => new(X, Y);
    public Vector2 Size() => new(Width, Height);
    public Vector2 BottomRight() => TopLeft() + Size();
    internal bool Contains(Point p) => p.X >= X && p.Y >= Y && p.X < X + Width && p.Y < Y + Height;
}
class TileMap {
    public Tile ground;
    public Tile this[int x, int y] => (x, y) == (20, 1) ? ground : default;
}
static class WorldGen {
    public static bool InWorld(int x, int y, int padding) => true;
    public static Point ToTileCoordinates(this Vector2 p) => new((int)p.X >> 4, (int)p.Y >> 4);
    public static Point ToPoint(this Vector2 p) => new((int)p.X, (int)p.Y);
}
static class Collision {
    public static int Wall = 1000, Ceiling = 1000;
    public static bool CanHitLine(Vector2 a, int w, int h, Vector2 b, int ww, int hh) =>
        Math.Abs(b.X) <= Wall && Math.Abs(b.Y) <= Ceiling && (Main.tile.ground.TileType != 1 ||
            (a.ToTileCoordinates() != new Point(20, 1) && b.ToTileCoordinates() != new Point(20, 1)));
    public static Vector2 TileCollision(Vector2 pos, Vector2 delta, int w, int h, int gravDir) => delta;
    public static bool SolidCollision(Vector2 pos, int w, int h) => Math.Abs(pos.X) > Wall;
    // Intersect a box and a flat-ended strip by testing their four separating axes.
    public static bool CheckAABBvLineCollision(Vector2 min, Vector2 size, Vector2 a, Vector2 b,
        float width, ref float distance) {
        Vector2 half = size / 2, delta = min + half - (a + b) / 2;
        Vector2 along = (b - a) / 2, axis = Vector2.Normalize(along);
        Vector2 normal = new(-axis.Y, axis.X);
        Vector2 bounds = half + Vector2.Abs(along) + Vector2.Abs(normal) * (width / 2);
        return Math.Abs(delta.X) <= bounds.X && Math.Abs(delta.Y) <= bounds.Y &&
            Math.Abs(Vector2.Dot(delta, axis)) <= along.Length() + Vector2.Dot(half, Vector2.Abs(axis)) &&
            Math.Abs(Vector2.Dot(delta, normal)) <= width / 2 + Vector2.Dot(half, Vector2.Abs(normal));
    }
}
static class MathHelper {
    public static Vector2 RotatedBy(this Vector2 v, float angle) => Vector2.Transform(v, Matrix3x2.CreateRotation(angle));
    public static Vector2 ToRotationVector2(this float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static Vector2 SafeNormalize(this Vector2 v, Vector2 fallback) =>
        v == Vector2.Zero ? fallback : Vector2.Normalize(v);
    public static float SmoothStep(float a, float b, float t) {
        t = Math.Clamp(t, 0, 1);
        return a + (b - a) * t * t * (3 - 2 * t);
    }
}
static class NPCID { public const int EaterofWorldsHead = 13, EaterofWorldsBody = 14, EaterofWorldsTail = 15; }
public class NPC {
    public int whoAmI, realLife = -1, type;
    public float[] ai = new float[4];
    public Rectangle Hitbox;
    public struct HitInfo {}
    public struct HitModifiers { public float SourceDamage; public int HitDirectionOverride; }
}
static class ModContent {
    public static Type ItemType<T>() => typeof(T);
    public static Type ProjectileType<T>() => typeof(T);
}
class Player {
    public bool active = true, dead = false, noItems = false, CCed = false, isOperatingAnotherEntity = false;
    public int heldProj, direction = 1, height = 42, width = 20;
    public Vector2 position;
    public float gravDir = 1;
    public Vector2 MountedCenter = Vector2.Zero;
    public Item HeldItem = new();
    public void ChangeDir(int direction) {}
    public void SetDummyItemTime(int time) {}
}
class Item { public Type type; public object ModItem = new EbbNeedle(); }
static class Main {
    public const int maxNPCs = 200, leftWorld = -10000, rightWorld = 10000;
    public static NPC[] npc = new NPC[maxNPCs];
    public static TileMap tile = new();
    public static bool[] tileSolid = { false, true, false }, tileSolidTop = { false, false, true };
    public static int myPlayer, maxPlayers = 2, netMode = NetmodeID.Server;
    public static Player[] player = { new(), new() };
    public static Vector2 MouseWorld;
}
static class NetmodeID { public const int Server = 2; }
static class PlayerInput { public static class Triggers { public static class Current { public static bool MouseLeft; } } }
class Projectile {
    public float[] ai = { 1, 0, 0 };
    public int whoAmI = 0, owner = 0, damage = 340, timeLeft, jetDamage;
    public int[] localNPCImmunity = new int[200];
    public float knockBack = 7;
    public bool killed, netUpdate;
    public Vector2 Center, velocity;
    public void Kill() => killed = true;
    public object GetSource_FromThis() => this;
    public void NewProjectile(object source, Vector2 pos, Vector2 velocity, Type type, int damage,
        float kb, int owner, float direction, int age, int facing) {
        if (facing != 1 || direction != -1 || age != 0) throw new Exception("vent direction");
        jetDamage += damage;
    }
}
public abstract class ModProjectile {
    internal Projectile Projectile = new();
    public abstract bool? CanDamage();
    public abstract bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox);
    public abstract bool? CanHitNPC(NPC target);
    public abstract void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone);
    public abstract void AI();
    public virtual void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) {}
}
class SeventhPressSteam : ModProjectile {
    public float HeightAt(int lane) => ClearHeight(lane);
""" + vent + """
}
class EbbNeedleThrust : ModProjectile {
    public float Reach => reach;
    private void SyncPosition() {}
    private bool CanSlide() => true;
    private bool InputBlocked() => false;
    private void PoseAndSound() => throw new Exception("server visuals");
""" + thrust + """
}
public partial class SeventhPressSwing : ModProjectile {
    private bool InputBlocked() => false;
    public Vector2 Landing() { FindLanding(); return clear ? landing : Vector2.Zero; }
    private void Animate() => throw new Exception("server visuals");
    public bool CheckPose() {
        if (Vector2.Distance(Stroke(8).At(200, 95), landing) > .01f) return false;
        bool overhead = false;
        for (int step = 10; step <= 80; step++)
            if ((Stroke(step / 10f).At(285, 48).Y - Projectile.Center.Y) * Gravity < -384) overhead = true;
        return overhead;
    }
""" + state + damage_window + ai + "\n" + pose_and_hits + "}\n" + variant, encoding="utf8")
    run(["dotnet", "run", "--project", str(work)], check=True)
