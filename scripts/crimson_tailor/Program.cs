using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Game = Terraria.Main;

int checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    checks++;
}
void Hit(CrimsonSeamTailor boss, int damage = 9_000_000)
{
    boss.NPC.life -= damage;
    boss.HitEffect(new NPC.HitInfo(damage));
    boss.NPC.checkDead();
}
void Run(CrimsonSeamTailor boss, int frames)
{
    for (int i = 0; i < frames; i++) boss.AI();
}
void Move(CrimsonSeamTailor boss, int frames)
{
    for (int i = 0; i < frames; i++)
    {
        boss.AI();
        boss.NPC.Center += boss.NPC.velocity;
    }
}
CrimsonSeamTailor Join(CrimsonSeamTailor source)
{
    using var stream = new MemoryStream();
    source.SendExtraAI(new BinaryWriter(stream));
    stream.Position = 0;
    var client = new CrimsonSeamTailor();
    client.NPC.ai = (float[])source.NPC.ai.Clone();
    client.NPC.Center = source.NPC.Center;
    client.NPC.velocity = source.NPC.velocity;
    client.NPC.life = source.NPC.life;
    client.NPC.lifeMax = source.NPC.lifeMax;
    client.NPC.defDamage = source.NPC.defDamage;
    client.NPC.defDefense = source.NPC.defDefense;
    client.ReceiveExtraAI(new BinaryReader(stream));
    Check(stream.Length == 30 && stream.Position == stream.Length && client.Phase == source.Phase &&
        client.Tick == source.Tick && client.Encounter == source.Encounter && client.Focus == source.Focus &&
        client.DashAxis == source.DashAxis && client.DashTime == source.DashTime &&
        client.NPC.dontTakeDamage == source.NPC.dontTakeDamage, "late join phase and gates");
    return client;
}
void Pass(CrimsonSeamTailor boss, int xSign, int ySign)
{
    int slot = 0;
    Vector2 axis = boss.DashAxis;
    Check(boss.Pattern.DashFrame == 46 && Math.Sign(axis.X) == xSign && Math.Sign(axis.Y) == ySign, "route and lock");
    var client = Join(boss);
    int shots = Projectile.Shots.Count;
    Game.netMode = NetmodeID.MultiplayerClient;
    Move(client, 14);
    Game.netMode = NetmodeID.Server;
    Check(client.NPC.velocity == axis * 56 && Projectile.Shots.Count == shots, "predict dash without duplicating cuts");
    Vector2 start = boss.NPC.Center;
    Move(boss, 13);
    Check(!boss.CanHitPlayer(Game.LocalPlayer, ref slot) && boss.NPC.Center == start, "freeze until dash");
    for (int i = 0; i < 18; i++)
    {
        Move(boss, 1);
        Check(boss.NPC.damage == 186 && boss.CanHitPlayer(Game.LocalPlayer, ref slot) &&
            boss.NPC.velocity == axis * 56 && boss.DashTime == 18 - i, "18 contact frames at master damage");
    }
    Check(MathF.Abs(Vector2.Distance(start, boss.NPC.Center) - 1008) < .01f, "1008 pixel pass");
    Move(boss, 1);
    Check(!boss.CanHitPlayer(Game.LocalPlayer, ref slot) && boss.NPC.damage == 0, "contact ends after 18 frames");
}
int Count<T>() => Game.npc.Count(n => n.active && n.type == ModContent.NPCType<T>());
CrimsonSeamTailor Boss() => (CrimsonSeamTailor)Game.npc.Single(n => n.active && n.Logic is CrimsonSeamTailor).Logic;

// Rebuild every frame from the synced age, including jumps at the lock and recoil boundaries.
for (int age = 0; age <= 60; age++)
{
    var silk = new SpinThreadFrame(age, false);
    Check(silk.Turning == (age < 18), "last turn fixes the angle for 32 frames");
    Check(silk.Cutting == (age is >= 50 and < 55), "five-frame spin cut");
    Check((silk.Recoil > 0) == (age >= 55) && !(silk.Cutting && silk.Recoil > 0), "unlit silk after cut");
    Check(silk.SilverFlash == 0, "no graze flash from timing alone");
    if (age < 43) Check(silk.Tension == 0, "do not squeeze silk early");
    if (age is >= 43 and < 50)
        Check(silk.Tension > new SpinThreadFrame(age - 1, false).Tension, "tighten on each of the last seven ticks");
    for (int graze = 43; graze < 50; graze++)
        Check((new SpinThreadFrame(age, age >= graze).SilverFlash > 0) == (age >= graze && age < 55),
            "local graze during lock, no silver star left on recoil");
}

var knotType = new StarKnot();
knotType.NPC.type = ModContent.NPCType<StarKnot>();
knotType.SetStaticDefaults();
var world = new TailorWorld();
world.Load();
world.ClearWorld();
world.LoadWorldData(new TagCompound());
Player p = Game.LocalPlayer;
Check(!TailorWorld.DownedCrimsonTailor && !TailorWorld.CanRematch(p), "old world, no skip");
NPC.MaxMoonLordCountdown = NPC.MoonLordCountdown = 3600;
Game.netMode = NetmodeID.MultiplayerClient;
world.PreUpdateTime();
Check(Count<CrimsonSeamTailor>() == 0 && NPC.MoonLordCountdown == 3600, "clients cannot spawn");
Game.netMode = NetmodeID.Server;
foreach (Player player in Game.player) player.dead = true;
NPC.MoonLordCountdown = 1;
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 0 && Count<CrimsonSeamTailor>() == 0, "no survivor at expiry");
foreach (Player player in Game.player) player.dead = false;
NPC.MoonLordCountdown = 3600;
foreach (NPC n in Game.npc) n.active = true;
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 3600, "full pool retries");
foreach (NPC n in Game.npc) n.active = false;
NPC.ScalingPlayers = 2;
world.PreUpdateTime();
var fight = Boss();
Check(fight.Chain && NPC.MoonLordCountdown == 0 && NetMessage.Sent.Contains(MessageID.MoonlordHorror), "four pillars");
NPC.MoonLordCountdown = 1;
world.PreUpdateTime();
Check(Count<CrimsonSeamTailor>() == 1 && NPC.MoonLordCountdown == 0, "collision suppressed");
Check(fight.NPC.life == 121500 && fight.NPC.lifeMax == 121500 && fight.NPC.defDamage == 186 &&
    fight.NPC.defense == 36, "master duo");
Check(TailorRules.Flight * 6 == 210 && TailorRules.Slash * 6 == 264 && TailorRules.Doom * 6 == 1200 &&
    TailorRules.Boundary * 6 == 210, "master hazards");
var loot = new Terraria.GameContent.ItemDropRules.NPCLoot();
fight.ModifyNPCLoot(loot);
int potion = 0;
fight.BossLoot(ref potion);
Check(loot.PersonalItem == typeof(CrimsonThreadShard) && loot.Amount == 1 &&
    potion == ItemID.SuperHealingPotion, "personal shard rule and potion");
Run(fight, 100);
Check(fight.Tick == 0 && Projectile.Shots.Count == 0 && fight.SealTime == 0, "arrival breathing room");
Run(fight, 46);
Vector2 locked = fight.DashAxis;
Check(locked != default && fight.NPC.velocity == default, "dash lock");
foreach (Player player in Game.player) player.Center = new(500, 0);
Run(fight, 14);
Check(fight.NPC.velocity == locked * 56 && fight.DashTime == 18, "dash retains advertised direction");
foreach (Player player in Game.player) player.Center = default;
Run(fight, 420);
Check(TailorRules.SpinWarning - TailorRules.SpinSweep >= 30 && TailorRules.NeedleOffset(80) == 32 &&
    TailorRules.NeedleOffset(500) == 132, "spin safety and close needle origin");
Check(Projectile.Shots.Contains(ThreadKind.Needle) && Projectile.Shots.Contains(ThreadKind.Shuttle) &&
    Projectile.Shots.Contains(ThreadKind.Cut) && Projectile.Shots.Contains(ThreadKind.Finisher), "opening attacks");
Check(MathF.Abs(TailorRules.NeedleSpeed - 22.8f) < .001f && TailorRules.StarSpeed == 6 &&
    MathF.Abs(TailorRules.RecallSpeed - 37.2f) < .001f, "live needle, star and recall speed");
Check(TailorRules.ThrowTicks == 30 && MathF.Abs(TailorRules.ThrowStep(1) - 25.2f) < .001f &&
    MathF.Abs(Enumerable.Range(1, 30).Sum(TailorRules.ThrowStep) - 735f) < .001f, "original tether reach");
Check(TailorRules.RecallTick == 49 && Enumerable.Range(31, 18).All(t => TailorRules.ThrowStep(t) == 0),
    "shuttle waits 18 ticks");
Run(fight, 179);
Check(fight.Tick % 300 == 59 && fight.DashAxis != default, "seal ready just before dash");
Hit(fight, 500);
Check(fight.SealTime == 0 && fight.EchoTime > 0 && fight.NPC.life == 121500, "single seal");
Run(fight, 59);
Check(fight.DashTime == 0 && fight.Tick % 300 == 59, "teleport restarts full telegraph");
Run(fight, 1);
Check(fight.DashTime == 18, "rescheduled dash");
Game.ActiveProjectiles = [new() { ModProjectile = new TailorThread(fight) },
    new() { ModProjectile = new TailorThread(new CrimsonSeamTailor()) }];
Hit(fight, 48599);
Check(fight.Phase == Act.Hunt && fight.NPC.life == 72901, "one point above 60%");
Hit(fight, 1);
Check(fight.Phase == Act.Cross && fight.Tick == -36 && fight.NPC.life == 72900 &&
    fight.InPursuit && fight.Woven && !fight.NPC.dontTakeDamage && fight.DashTime == 0 &&
    Game.ActiveProjectiles[0].Killed && !Game.ActiveProjectiles[1].Killed, "one clean turn at exactly 60%");
Game.ActiveProjectiles = [];
Projectile.Shots.Clear();
Move(fight, 18);
Hit(fight, 100);
Check(Join(fight).Tick == -18 && fight.NPC.life == 72800, "vulnerable turn does not replay");
Move(fight, 18);
Check(Projectile.Shots.Count == 0, "turn clears the stage");
Move(fight, 1);
Check(Projectile.Shots.SequenceEqual(new[] { ThreadKind.Spin }), "second act opens with spin");
Move(fight, 91);
Check(Projectile.Shots.Skip(1).SequenceEqual(new[] { ThreadKind.Cut, ThreadKind.Cut, ThreadKind.Cut,
    ThreadKind.Cut, ThreadKind.Finisher }), "five cuts before reverse dash");
Move(fight, 68);
Pass(fight, -1, 1);
Move(fight, 88);
Check(fight.Tick == 280 && fight.NPC.velocity == default && !fight.NPC.dontTakeDamage &&
    Projectile.Shots.Count(k => k == ThreadKind.Needle) == 8 && Projectile.Shots.Last() == ThreadKind.Shuttle,
    "return volley and counterattack window");
Move(fight, 57);
Check(fight.Pattern.Cycle == 1 && fight.Pattern.Beat == 1 && Projectile.Shots.Last() == ThreadKind.Spin,
    "second act repeats without transition");
Move(fight, 172);
Check(fight.Pattern.DashFrame == 59 && fight.SealTime == 480, "second act can charge a seal");
Hit(fight, 500);
Check(fight.Pattern.Beat == 114 && fight.NPC.life == 72800, "counter never rewinds through the opening spin");
Move(fight, 59);
foreach (Player player in Game.player) player.dead = true;
Check(!fight.NPC.HasValidTarget && fight.HasAim && fight.CueDirection == fight.DashAxis,
    "keep the locked warning while the replacement target is in flight");
Move(fight, 119);
Check(!fight.HasAim, "withdraw the warning when the server cancels the pass");
Check(fight.NPC.active && fight.Pattern.Beat == 114 && fight.DashAxis == default && fight.NPC.damage == 0,
    "no unresolved dash after temporary absence");
foreach (Player player in Game.player) player.dead = false;
Move(fight, 59);
Check(fight.Pattern.DashFrame == 59 && fight.DashTime == 0 && fight.DashAxis != default,
    "returning player receives full warning");
Hit(fight);
Hit(fight);
Run(fight, 239);
Check(fight.Phase == Act.Stitch && fight.NPC.life == 36450 && Count<StarKnot>() == 1, "overkill + one knot");
var knotNpc = Game.npc.Single(n => n.active && n.Logic is StarKnot);
Check(knotNpc.life == 9315 && knotNpc.lifeMax == 9315 && knotNpc.damage == 0, "master duo knot");
var mirror = Join(fight);
Check(mirror.NPC.dontTakeDamage && mirror.Tick == 239, "late join in weave");
Run(fight, 1);
fight.BreakKnot();
Run(fight, 15);
Check(!fight.Open && fight.Phase == Act.Cage && Projectile.Shots.Count(t => t == ThreadKind.Execution) == 1, "timeout cuts once");
foreach (Player player in Game.player) player.dead = true;
Game.player[5].dead = false;
Netplay.Clients[5].PendingTermination = true;
Run(fight, 120);
Check(!fight.NPC.active && !TailorWorld.DownedCrimsonTailor, "disconnecting player cannot keep fight alive");
foreach (NPC n in Game.npc) n.active = false;
p.dead = false;
Game.player[1].dead = false;
Game.player[1].Center = new(TailorRules.Radius, 0);
Game.player[3].dead = false;
Game.player[3].Center = new(5000, 0);
Game.player[4].dead = false;
Netplay.Clients[4].State = 9;
NPC.MaxMoonLordCountdown = NPC.MoonLordCountdown = 720;
NPC.ScalingPlayers = 1;
world.PreUpdateTime();
fight = Boss();
Check(fight.NPC.life == 90000 && fight.NPC.lifeMax == 90000, "master solo");
Check(fight.Chain && NPC.MoonLordCountdown == 0, "sigil retry");
Projectile.Shots.Clear();
Hit(fight);
Run(fight, 90);
Check(fight.Phase == Act.Cross && fight.Tick == 54 && fight.NPC.life == 27000 &&
    Join(fight).NPC.dontTakeDamage && Projectile.Shots.SequenceEqual(new[] { ThreadKind.Spin }),
    "lethal burst pays for both health bars but spin completes");
Run(fight, 1);
Check(fight.Phase == Act.Stitch && fight.Tick == 0, "no extra hit to start weave");
Run(fight, 239);
knotNpc = Game.npc.Single(n => n.active && n.Logic is StarKnot);
Check(knotNpc.life == 6900 && knotNpc.lifeMax == 6900 && knotNpc.damage == 0, "master solo knot");
knotNpc.life -= 100;
NPC.ScalingPlayers = 2;
knotNpc.Logic.AI();
Check(knotNpc.life == 6800 && knotNpc.lifeMax == 6900, "late join preserves damaged knot");
knotNpc.life = 0;
knotNpc.checkDead();
Run(fight, 1);
Check(fight.Open && fight.Phase == Act.Stunned && fight.NPC.defense == 0, "last frame save");
Hit(fight);
Hit(fight);
Run(fight, 22);
Check(fight.Phase == Act.Stunned && fight.Tick == 126 && fight.NPC.life == 4500, "spent stun skips to reattachment");
Run(fight, 24);
Check(fight.Phase == Act.Cage && fight.Tick == 0 && Join(fight).NPC.dontTakeDamage, "burst cannot bypass final act");
Run(fight, 60);
Check(fight.DashTime == 18 && fight.NPC.damage == 186, "first cage pass even at 5%");
Run(fight, 43);
Check(fight.Phase == Act.Cage && fight.Tick == 103, "finish the crossing cuts");
Run(fight, 1);
Check(fight.Phase == Act.Curtain && fight.Tick == 0, "automatic curtain without another hit");
Run(fight, 216);
Check(fight.Phase == Act.Curtain && fight.NPC.life == 4500 && Count<StarKnot>() == 0, "5% lock, no knot");
Run(fight, 24);
Check(fight.Phase == Act.Shatter && !TailorWorld.DownedCrimsonTailor, "intercept before loot");
Run(fight, 36);
Check(TailorWorld.DownedCrimsonTailor && !fight.NPC.active && NPC.MoonLordCountdown == 60, "chain victory");
Check(fight.NPC.playerInteraction.SequenceEqual(new[] { true, true, false, false, false, false }),
    "nearby allies eligible for individual shards including radius edge");
Check(Game.player.Take(2).All(x => !x.sick && x.potionDelay == 0 && x.statLife == x.statLifeMax2), "party restored");
Check(TailorView.RestoreFlashes == 0, "server restores both players without drawing");
Check(Game.player.Skip(2).All(x => x.sick && x.statLife == 13) && ModPacket.Sent.Count == 2, "dead, distant, connecting excluded");
NPC.MoonLordCountdown = 1;
Netplay.Clients[0].PendingTermination = true;
foreach (NPC n in Game.npc)
{
    n.type = 1;
    n.active = true;
}
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 11 && NPC.MoonAttempts == 0, "full pool keeps landing");
Game.npc[0].active = false;
NPC.MoonLordCountdown = 1;
NPC.Failures = 1;
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 11 && NPC.MoonAttempts == 1, "void spawn failed, retry pending");
NPC.MoonLordCountdown = 1;
world.PreUpdateTime();
world.PreUpdateTime();
Check(Game.npc.Single(n => n.active && n.type == NPCID.MoonLordCore).target == 1 &&
    NPC.MoonLordCountdown == 0 && NPC.MoonAttempts == 2, "one landing on edge fighter, skipping disconnect");
Netplay.Clients[0].PendingTermination = false;
foreach (NPC n in Game.npc) n.active = false;
var save = new TagCompound();
world.SaveWorldData(save);
world.ClearWorld();
world.LoadWorldData(save);
Check(TailorWorld.DownedCrimsonTailor, "save reload");
// SubworldLibrary selects the destination before saving the previous world.
Game.netMode = NetmodeID.SinglePlayer;
ShatteredFirmamentSystem.InMainWorld = false;
var departing = new TagCompound();
world.SaveWorldData(departing);
world.ClearWorld();
world.LoadWorldData(save); // even an old copied flag cannot unlock the subworld
Check(!TailorWorld.DownedCrimsonTailor, "no subworld unlock");
ShatteredFirmamentSystem.InMainWorld = true;
var returning = new TagCompound();
world.SaveWorldData(returning);
Check(returning.Count == 0, "subworld never stores main-world completion");
world.ClearWorld();
world.LoadWorldData(departing);
Check(TailorWorld.DownedCrimsonTailor, "main-world completion survives travel");
Game.netMode = NetmodeID.Server;
using var data = new MemoryStream();
world.NetSend(new BinaryWriter(data));
world.ClearWorld();
data.Position = 0;
world.NetReceive(new BinaryReader(data));
Check(data.Length == 1 && TailorWorld.DownedCrimsonTailor, "world sync");
foreach (int ticks in new[] { 60, 720, 3600 })
{
    NPC.MoonLordCountdown = ticks;
    world.PreUpdateTime();
    Check(NPC.MoonLordCountdown == ticks && Count<CrimsonSeamTailor>() == 0, "2A passthrough " + ticks);
}
NPC.NewNPC(null, 0, 0, NPCID.MoonLordCore);
NPC.MoonLordCountdown = 1;
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 0 && !TailorWorld.CanRematch(p), "no duplicate core");
foreach (NPC n in Game.npc) n.active = false;
var restore = PacketHandler.Handlers[PacketType.CrimsonTailorRestore];
var frame = ModPacket.Sent[0].bytes;
Check(frame.Length == 5 && frame[0] == 199 && (byte)PacketType.CrimsonTailorRequest == 200, "packet framing");
void Receive(int size) => restore(new BinaryReader(new MemoryStream(frame, 1, 4)), 0, size);
p.statLife = 1;
Receive(5);
Game.netMode = NetmodeID.MultiplayerClient;
Receive(4);
Receive(6);
Netplay.Connection.State = 9;
Receive(5);
Check(p.statLife == 1, "wrong direction, truncation, trailing, handshake");
Check(TailorView.RestoreFlashes == 0, "invalid restore does not show a rescue");
Netplay.Connection.State = 10;
Receive(5);
Check(p.statLife == 500, "owner healed");
Check(TailorView.RestoreFlashes == 1, "accepted owner restore lights once");
p.statLife = 9;
Receive(5);
Check(p.statLife == 9, "no replay");
Check(TailorView.RestoreFlashes == 1, "replayed restore does not repeat the light");
Game.netMode = NetmodeID.Server;
world.ClearWorld();
NPC.downedMoonlord = true;
NPC.MoonLordCountdown = 3600;
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 3600 && !TailorWorld.CanRematch(p), "old Moon Lord world");
NPC.MoonLordCountdown = 0;
var summon = PacketHandler.Handlers[PacketType.CrimsonTailorRequest];
summon(null, 0, 1);
p.HeldItem.type = ModContent.ItemType<CrimsonShuttle>();
summon(null, 0, 2);
summon(null, 4, 1);
Netplay.Clients[0].PendingTermination = true;
summon(null, 0, 1);
Check(!TailorWorld.CanRematch(p), "disconnecting player cannot summon");
Netplay.Clients[0].PendingTermination = false;
Check(Count<CrimsonSeamTailor>() == 0, "invalid summon");
summon(null, 0, 1);
summon(null, 0, 1);
fight = Boss();
Check(!fight.Chain && Count<CrimsonSeamTailor>() == 1, "standalone rematch");
Hit(fight, fight.NPC.lifeMax / 2);
Check(fight.Phase == Act.Cross && fight.NPC.life == fight.NPC.lifeMax / 2, "preserve damage crossing turn");
Run(fight, 91);
Hit(fight, fight.NPC.lifeMax / 5);
Run(fight, 20);
fight.BreakKnot();
mirror = Join(fight);
Check(mirror.Open && mirror.StitchEnd == 50, "late join sees shortened weave");
Run(fight, 29);
Check(fight.Open && fight.Phase == Act.Stitch, "rift visible before recoil");
Run(fight, 1);
Check(fight.Phase == Act.Stunned && fight.NPC.defense == 0, "early knot resolves in 30 ticks");
Hit(fight, 15000);
Run(fight, 149);
Check(fight.Phase == Act.Stunned && fight.NPC.defense == 0 && !fight.NPC.dontTakeDamage,
    "normal break keeps its full punish window");
Run(fight, 1);
Projectile.Shots.Clear();
Move(fight, 46);
Pass(fight, 1, -1);
Move(fight, 82);
Pass(fight, -1, -1);
Move(fight, 100);
Check(fight.Tick == 292 && fight.NPC.velocity == default && !fight.NPC.dontTakeDamage &&
    Projectile.Shots.Count == 14 && Projectile.Shots.Count(k => k == ThreadKind.Cut) == 12 &&
    Projectile.Shots.Contains(ThreadKind.Spin) && Projectile.Shots.Contains(ThreadKind.Finisher),
    "two rising passes and five paired cuts, no stray volley");
Move(fight, 241);
Check(fight.Pattern.DashFrame == 59 && fight.SealTime == 480, "seal ready on return pass");
Hit(fight, 500);
Check(fight.Pattern.Beat == 114 && fight.DashAxis == default && fight.EchoTime > 0, "only rewind second warning");
Move(fight, 46);
Pass(fight, 1, -1);
Hit(fight);
Run(fight, 276);
Check(!fight.NPC.active && NPC.MoonLordCountdown == 0 && p.statLife == 9 && ModPacket.Sent.Count == 2, "standalone loot only");
foreach (NPC n in Game.npc) n.active = false;
TailorWorld.Complete(true, p.Center, 42);
NPC.Failures = 100;
int attempts = NPC.MoonAttempts;
for (int i = 0; i < 30 && NPC.MoonLordCountdown > 0; i++)
{
    NPC.MoonLordCountdown = 1;
    world.PreUpdateTime();
}
Check(NPC.MoonAttempts - attempts == 19 && NPC.MoonLordCountdown == 0 && TailorWorld.CanRematch(p),
    "persistent failure ends retries and unlocks summons");
TailorWorld.Complete(true, p.Center, 43);
NPC.MoonLordCountdown = 1;
world.PreUpdateTime();
NPC.NewNPC(null, 0, 0, NPCID.MoonLordCore);
attempts = NPC.MoonAttempts;
world.PreUpdateTime();
Check(NPC.MoonLordCountdown == 0 && NPC.MoonAttempts == attempts, "foreign core cancels pending retry");
Game.netMode = NetmodeID.SinglePlayer;
TailorWorld.Complete(false, p.Center, 44);
TailorWorld.Complete(true, p.Center + new Vector2(TailorRules.Radius + 100, 0), 45);
Check(TailorView.RestoreFlashes == 1, "no light for standalone or out-of-range player");
p.statLife = 10;
TailorWorld.Complete(true, p.Center, 46);
Check(TailorView.RestoreFlashes == 2 && p.statLife == p.statLifeMax2, "solo chain lights only the restored local player");
Console.WriteLine($"PASS: {checks} Crimson Seam Tailor checks");
