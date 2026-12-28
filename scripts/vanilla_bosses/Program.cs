using System;
using System.Linq;
using FracturedRefrain.Common.VanillaBosses;
using static FracturedRefrain.Common.VanillaBosses.BossRules;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

for (int mask = 0; mask < 8; mask++)
    Check(Enabled((mask & 1) != 0, (mask & 2) != 0, (mask & 4) != 0) == (mask == 1), $"gate {mask}");

// tML 2026.10.3.1 ScaleStats_ApplyGameMode -> ScaleStats_ApplyMultiplayerStats.
// Each segment truncates before summation. Skeletron uses float arithmetic.
foreach (var (name, hp, factor, count, solo, duo) in new[]
{
    ("King Slime", SlimeLife, .7, 1, 5040, 6805),
    ("Eye", EyeLife, .65, 1, 6242, 8426),
    ("Eater", SegmentLife, .7, 72, 24624, 33264),
    ("Brain", BrainLife, .85, 1, 6240, 8424),
    ("Queen Bee", BeeLife, .7, 1, 9360, 12636),
    ("Deerclops", DeerclopsLife, .85, 1, 18207, 24579),
    ("Skeletron", SkullLife, 1.0, 1, 14999, 20248),
    ("Wall", WallLife, .7, 1, 25200, 34020),
    ("Queen Slime", QueenLife, .8, 1, 48001, 64801),
    ("Destroyer", DestroyerLife, .75, 1, 198001, 267301),
    ("Retinazer", RetinazerLife, .75, 1, 49200, 66421),
    ("Spazmatism", SpazmatismLife, .75, 1, 56399, 76139),
    ("Prime", PrimeLife, .75, 1, 76800, 103680),
    ("Plantera", PlanteraLife, .7, 1, 97200, 131220),
    ("Golem", GolemLife, .75, 1, 66002, 89103),
    ("Golem head", GolemHeadLife, .75, 1, 50400, 68040),
    ("Fists", FistLife, .75, 2, 33598, 45358),
    ("Betsy", BetsyLife, .75, 1, 114750, 154912),
    ("Duke", DukeLife, .65, 1, 105599, 142559),
    ("Empress", EmpressLife, .7, 1, 158400, 213841),
    ("Cultist", CultistLife, .75, 1, 101999, 137699),
    ("Core", CoreLife, .75, 1, 122400, 165240),
    ("Moon head", MoonHeadLife, .75, 1, 109199, 147419),
    ("Hands", HandLife, .75, 2, 122400, 165240)
})
{
    int Total(float balance) => count * (name is "Skeletron" or "Queen Slime" or "Cultist"
        ? (int)(hp * 3f * (float)factor * balance * .85f)
        : (int)(hp * 3 * factor * balance * .85f));
    Check(Total(1f) == solo && Total(1.35f) == duo, $"{name} HP {Total(1f)}/{Total(1.35f)}");
}

// The Martian Saucer uses the mode multiplier alone, even with two players.
Check(SaucerCoreLife * 3 == 36000 && TurretLife * 3 == 18000 && CannonLife * 3 == 12600 &&
    (SaucerCoreLife + 2 * (TurretLife + CannonLife)) * 3 == 97200, "Martian Saucer");

int[] damage = { Gel, Fang, Spit, Phantom, Bubble, Sting, Bone, Volley, Sweep, Slag };
Check(damage.Select(RawDamage).SequenceEqual(new[] { 11, 13, 15, 28, 23, 17, 19, 20, 36, 22 }), "raw damage");
Check(damage.All(d => RawDamage(d) * 6 == d), "Master x6");
int[] hardmode = { Laser, Probe, Sniper, Flame, Saw, Petal, Thorn, Spore, Column, Quake, TempleBeam,
    Frost, Fireball, Arc, Star };
Check(hardmode.All(d => RawDamage(d) * 6 == d) && hardmode.Select(RawDamage).SequenceEqual(
    new[] { 29, 34, 45, 30, 31, 33, 39, 35, 58, 39, 56, 37, 39, 46, 59 }), "Hardmode Master x6");
Check(damage.Concat(hardmode).Select(d => (int)(RawDamage(d) * 6 * ShotDamage)).SequenceEqual(new[]
{
    82, 97, 112, 210, 172, 127, 142, 150, 270, 165,
    217, 255, 337, 225, 232, 247, 292, 262, 435, 292, 420, 277, 292, 345, 442
}), "Master nominal hits after source multiplier");
var destroyer = new PierceHistory();
object firstPart = new(), second = new();
Check(destroyer.Record(firstPart, 7, true) == 1 && destroyer.Record(firstPart, 8, true) == 1 &&
    destroyer.Record(second, 8, true) == .6f && destroyer.Record(second, 8, true) == .6f &&
    Enumerable.Range(0, 100).All(_ => destroyer.Record(new object(), 21, true) == .35f) &&
    destroyer.Record(firstPart, 22, true) == 1, "Destroyer distinct parts, floor and 15-tick reset");
int perch = 0;
for (int i = 1; i <= 120; i++)
{
    perch = PerchTicks(perch, i % 2 == 0 ? 224 : -224, -160);
    Check((perch >= PerchLimit) == (i == 120), "high platform threshold");
}
Check(PerchTicks(119, 225, -200) == 0 && PerchTicks(119, 0, -159) == 0, "perch interrupted");

Check(PierceWindow == 15 && PierceScale(1) == 1 && PierceScale(2) == .8f &&
    PierceScale(3) == .65f && Enumerable.Range(4, 197).All(i => PierceScale(i) == .5f), "pierce floor");
var history = new PierceHistory();
object head = new(), body = new();
Check(history.Record(head, 1) == 1 && history.Record(head, 3) == 1 &&
    history.Record(body, 15) == .8f && history.Record(body, 16) == 1, "distinct segments and time window");
Check(new PierceHistory().Record(body, 16) == 1, "separate projectiles");
Check(!BelowHalf(50, 100) && BelowHalf(49, 100) && BelowHalf(50, 101), "half threshold");
Check(FinishedRush(4, 3, 0) && FinishedRush(3, 3, 0) && !FinishedRush(4, 3, 3) &&
    !FinishedRush(4, 2, 0) && !FinishedRush(0, 3, 0), "dash finish");
Check(Enumerable.Range(1, 120).Where(DropBubble).SequenceEqual(new[] { 2, 10, 18 }), "dash bubbles");
byte round = 0;
int rows = 0;
for (int tick = 1; tick <= 1000; tick++)
{
    if (SlagDue(round, tick % VolleyPeriod))
    {
        Check(tick is 246 or 446 or 746 or 946, "slag spacing");
        rows++;
    }
    if (tick % VolleyPeriod == 0)
        round = NextRound(round);
    Check(round == tick / 100 % 5, "eye alternation");
}
Check(rows == 4 && round == 0, "volley cycle");
Check(WallEngaged(0, 0, 0, true, true, 3000f * 3000f), "mouth or linked eye in slot zero");
Check(!WallEngaged(1, 0, 0, true, true, 0) && !WallEngaged(-1, 0, 0, true, true, 0), "orphaned eye");
Check(!WallEngaged(0, 0, 0, false, true, 0) && !WallEngaged(0, 0, 0, true, false, 0) &&
    !WallEngaged(0, 0, 0, true, true, 3001f * 3001f), "dead, uninvolved or distant target");
for (int tick = 1; tick <= 180; tick++)
    Check(!WallEngaged(0, 0, tick / 180f, true, true, 0), "no damage during retreat");

// Below 3.5% and 2.5% HP vanilla adds two successive speed boosts.
float sprint = 5.05f * 1.35f + .35f;
float lastSprint = 5.65f * 1.35f + .35f;
float legendary = lastSprint * 1.1f + .2f;
foreach (int dir in new[] { -1, 1 })
foreach (float speed in new[] { 2.375f, sprint, lastSprint, legendary })
{
    float vx = dir * speed;
    for (int i = 0; i < 4; i++)
    {
        float first = WallFront(1000, 120, dir, i);
        for (int tick = 1; tick <= 30; tick++)
        {
            float center = 1000 + vx * tick;
            float front = WallFront(center, 120, dir, i);
            Check((front - center) * dir >= 71.99f && Math.Abs(front - first - vx * tick) < .001f,
                "warning follows wall front");
            Check(Math.Abs((front - center) * dir - (72 + 38 * i)) < .001f, "slag row order");
        }
    }
    Check(Math.Abs(WallShotSpeed(dir * 10, vx, dir) - vx - dir * 10) < .001f, "slag inherits speed");
    foreach (float aim in new[] { -1f, 0f, 5f, 10f })
        Check(WallShotSpeed(dir * aim, vx, dir) * 1.2f * dir > legendary * MoveSpeed,
            "even steep volleys outrun the faster Wall");
}
foreach (var (warning, duration) in new[] { (30, 0), (30, 120), (36, 24), (36, 40), (42, 120), (45, 8) })
{
    Check(!Live(0, warning, duration) && !Live(warning, warning, duration), "early damage");
    Check(DisplayAge(1, 200, warning, duration) == warning, "cannot predict activation");
    Check(DisplayAge(warning + 1, 200, warning, duration) == warning + duration + 1, "late expiry");
    Check(Live(warning + 1, warning, duration) == (duration > 0), "activation");
    Check(Live(warning + duration, warning, duration) == (duration > 0) &&
        !Live(warning + duration + 1, warning, duration), "expiry");
}
Console.WriteLine("PASS: 8 gates, 20 solo/duo fights, 25 damage values, piercing, phases, perch and Wall retreat/sprint.");
#if TEST_WALL_SHOTS
WallShotChecks.Run();
HardmodeChecks.Run();
NativeShotChecks.Run();
NativePressureChecks.Run();
#endif
