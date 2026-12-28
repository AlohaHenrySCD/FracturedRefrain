using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.Systems.AzureLoongFate;
using static FracturedRefrain.Common.Systems.AzureLoongRules;
using FateWorld = FracturedRefrain.Common.Systems.AzureLoongWorldSystem;
using Store = FracturedRefrain.Common.Systems.InvestigationWorldSystem;

static void Check(bool ok, string scenario)
{
    if (!ok)
        throw new Exception(scenario);
}

Check(GroundDamage * 6 == 108 && OrbDamage * 6 == 96 && SweepDamage * 6 == 126 && StrikeDamage * 6 == 126,
    "Master shock waves, orb, tail and lightning");
Check(GlideWindup == 24 && GlideTicks(false, false) == 238 && GlideTicks(false, true) == 175 &&
    GlideTicks(true, false) == 243 && GlideTicks(true, true) == 181, "glide timing preserves windup");
Check(MathF.Abs(GroundWaveSpeed(false) - 8.4f) < .001f && GroundWaveSpeed(true) == 12, "claw wave speed");
for (int tick = -1; tick < 150; tick++)
{
    int front = 2 + (tick - 20) * 3 / 5;
    for (int index = 0; index < 52; index++)
        Check(ChargedSegment(tick, index) == (tick >= 20 && index >= 2 && index <= front && index > front - 6),
            "20-tick warning, then six charged links at three links per five ticks");
}

// The offline NPC stubs do not run tML's scaling gate for zero-contact-damage parts.
string parts = Path.Combine(AppContext.BaseDirectory, "../../../../../Content/NPCs/Bosses/AzureLoong");
foreach (string part in new[] { "AzureLoongClawHitbox", "LoongThunderNode" })
{
    string[] lines = File.ReadAllLines(Path.Combine(parts, part + ".cs"));
    Check(lines.Any(line => line.Trim() == "NPCID.Sets.NeedsExpertScaling[Type] = true;"),
        $"{part} must opt into difficulty scaling");
    Check(!lines.Any(line => line.Contains("* bossAdjustment")), $"{part} should not use the head's HP reduction");
}

Check(CanFight(None, false, true, true, false) && CanFight(Slain, false, true, true, false), "start/rematch");
Check(!CanFight(None, false, true, false, false) && !CanFight(Slain, false, true, true, true), "evil/Wall gate");
Check(CanFight(Spared, true, true, true, false) && !CanFight(Spared, false, true, true, false)
    && !CanFight(Spared, true, false, true, false) && !CanFight(Spared, true, true, true, true), "spar only");
Check(!CanFight(Pending, false, true, true, false) && CanRecall((AzureLoongFate)(byte)Pending, true, true)
    && !CanRecall(Pending, false, true) && !CanRecall(None, true, true), "recall without fighting");
Main.netMode = NetmodeID.Server;
NPC.downedBoss2 = true;
var fateWorld = new FateWorld();
var voter = new Player();
void Decide(AzureLoongFate first)
{
    fateWorld.LoadWorldData(new TagCompound());
    Check(FateWorld.Fate == None, "missing fate key");
    FateWorld.MarkPending();
    var tag = new TagCompound();
    fateWorld.SaveWorldData(tag);
    fateWorld.ClearWorld();
    fateWorld.LoadWorldData(tag);
    Check(FateWorld.CanRecall, "restore pending after reload");

    var dragon = new AzureLoong { Fighting = false };
    dragon.NPC = Main.npc[0] = new NPC { ModNPC = dragon };
    FateWorld.Choose(voter, first);
    Check(FateWorld.Fate == Pending, "still airborne");
    dragon.Landed = true;
    FateWorld.Choose(new Player { Center = new(221, 0) }, first);
    FateWorld.Choose(new Player { dead = true }, first);
    FateWorld.Choose(voter, Pending);
    Main.netMode = NetmodeID.MultiplayerClient;
    FateWorld.Choose(voter, first);
    Check(FateWorld.Fate == Pending, "invalid requests");
    Main.netMode = NetmodeID.Server;
    FateWorld.Choose(voter, first);
    FateWorld.Choose(new Player { whoAmI = 1 }, first == Slain ? Spared : Slain);
    Check(FateWorld.Fate == first && dragon.NPC.Kills == (first == Slain ? 1 : 0)
        && dragon.TownSpawns == (first == Spared ? 1 : 0), "first valid choice wins once");
}

var world = new Store();
world.LoadWorldData(new TagCompound());
Check(!Store.CanEnterReality && !Store.HasAllClues, "legacy world");
const InvestigationClue six = InvestigationClue.AzureLoongFate;
Main.netMode = NetmodeID.Server;
Decide(Slain);
NetMessage.Broadcasts = 0;
foreach (var clue in Enum.GetValues<InvestigationClue>())
    Check(Store.TryRecord(clue) == (clue != six), "ordinary recording");
Check(!Store.HasClue(six) && Store.CanEnterReality && Store.CanReachTrueEnding && !Store.HasAllClues, "17/18");
Check(!Store.TryRedeemAzureLoongClue(), "too early");
NPC.downedMoonlord = true;
Check(!Store.TryRecord(six), "no automatic redemption");
Main.netMode = NetmodeID.MultiplayerClient;
Check(!Store.TryRedeemAzureLoongClue(), "client cannot redeem");
Main.netMode = NetmodeID.Server;
ShatteredFirmamentSystem.InMainWorld = false;
Check(!Store.TryRedeemAzureLoongClue(), "subworld");
ShatteredFirmamentSystem.InMainWorld = true;
Check(Store.TryRedeemAzureLoongClue() && Store.HasAllClues && !Store.TryRedeemAzureLoongClue()
    && NetMessage.Broadcasts == 18, "18/18 once");
var save = new TagCompound();
world.SaveWorldData(save);
world.ClearWorld();
world.LoadWorldData(save);
Check(Store.HasAllClues, "preserve previously earned 06");
world.ClearWorld();
Decide(Spared);
Check(!Store.TryRedeemAzureLoongClue() && Store.TryRecord(six) && !Store.TryRecord(six), "mercy");
// A late joiner sees the same completed reflection and Guide aside as the host.
Check(Store.TryRecord(InvestigationClue.OldBookLoan) && Store.GuideHint == InvestigationHint.None,
    "two clues leave the held item hint alone");
Check(Store.TryRecord(InvestigationClue.DungeonBell) && Store.GuideHint == InvestigationHint.Early,
    "third clue enables the Guide aside");
using (var wire = new MemoryStream())
{
    world.NetSend(new BinaryWriter(wire));
    world.ClearWorld();
    Main.netMode = NetmodeID.MultiplayerClient;
    Check(!Store.HasClue(six) && Store.GuideHint == InvestigationHint.None, "no carryover");
    wire.Position = 0;
    world.NetReceive(new BinaryReader(wire));
    Check(wire.Length == sizeof(int) && Store.HasClue(six) && Store.GuideHint == InvestigationHint.Early,
        "late join after reflection");
    Main.netMode = NetmodeID.Server;
}
var mercySave = new TagCompound();
world.SaveWorldData(mercySave);
world.ClearWorld();
world.LoadWorldData(mercySave);
Check(Store.HasClue(six) && Store.GuideHint == InvestigationHint.Early, "reload after reflection");
Check(new InvestigationProgress(0x1ff).CanEnterReality && !new InvestigationProgress(0xff).CanEnterReality
    && !new InvestigationProgress(0b011_011_011_011_011).CanEnterReality, "nine and two per group");
Check(!new InvestigationProgress(0x1fff).CanReachTrueEnding &&
    new InvestigationProgress(0x3fff).CanReachTrueEnding, "fourteen");

foreach (float slot in new[] { -1f, -0.5f, 1.5f, Main.maxNPCs, float.MaxValue, float.NaN, float.PositiveInfinity })
    Check(LoongOwner.Head(slot, 1) == null && LoongOwner.Node(slot, 1, 1) == null, "D-03 bounds");
var head = new AzureLoong { Encounter = LoongOwner.NextId() };
var owner = Main.npc[^1] = new NPC { ModNPC = head };
var orb = Main.npc[0] = new NPC { ai = [Main.maxNPCs - 1, 38, -2, head.Encounter] };
orb.ModNPC = new LoongThunderNode { NPC = orb };
Check(LoongOwner.Node(0, -2, 1) != null && LoongOwner.Node(0, 3, 1) == null, "reused node");
owner.life = 0;
Check(LoongOwner.Node(0, -2, 1) == null, "dead owner");
owner.life = 1;
head.Fighting = false;
Check(LoongOwner.Node(0, -2, 1) == null, "resting owner");
head.Fighting = true;
head.Encounter = LoongOwner.NextId();
Check(LoongOwner.Node(0, -2, 1) == null, "reused head");
Console.WriteLine("PASS: part scaling flags, summon, pending choice, 06 and Guide late join/reload, 17/18, endings, redemption, D-03");
