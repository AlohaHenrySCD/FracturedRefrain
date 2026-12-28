// Exercise the real tML hooks and save formats without a running game.
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.UI;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Net.Sockets;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

Terraria.Program.SavePath = AppContext.BaseDirectory;
Main.dedServ = Main.gameMenu = true;
Main.netMode = NetmodeID.Server;
Lang.InitializeLegacyLocalization();
StarterWeaponChecks.Run();

var rewards = new RehearsalRewards();
int bells = 0, knots = 0;
bool Give(bool star)
{
    if (star)
        knots++;
    else
        bells++;
    return true;
}
for (int i = 0; i < 14; i++)
    rewards.Catch(Give);
Check(bells == 1 && knots == 0, "No early reward");
rewards.Catch(Give);
Check(knots == 1, "Fifteenth catch");
rewards.Catch(Give);
Check(bells == 1 && knots == 1, "No repeat");
var next = new RehearsalRewards();
next.Catch(_ => false);
next.Catch(Give);
Check(bells == 2, "New round and retry after full drop slots");

var recovery = new BounceRecovery();
recovery.Spend();
for (int i = 0; i < 600; i++)
    recovery.Update(false);
Check(recovery.WaitingForGround, "Cooldown cannot expire in midair");
recovery.Update(true);
for (int i = 0; i < 269; i++)
    recovery.Update(false);
Check(!recovery.Ready, "Cooldown early");
recovery.Update(false);
Check(recovery.Ready, "Cooldown late");
float speed = RehearsalRules.JumpSpeed(0.4f), rise = 0;
while ((speed += 0.4f) < 0)
    rise -= speed;
Check(Math.Abs(rise - 112) < 6, "Jump height");

foreach (int count in new[] { 0, 1, 4, 5, 7, 8, 9 })
{
    Check(Fer.DefenseTier(count, false) == (count >= 8 ? 2 : count >= 5 ? 1 : 0), "Wave start");
    Check(Fer.DefenseTier(count, true) == (count >= 8 ? 2 : count > 0 ? 1 : 0), "Wave end");
}
Check(Fer.DefenseDamage(150) == 30 && Fer.DefenseDamage(240) == 48, "Early damage");
Main.hardMode = true;
Check(Fer.DefenseDamage(150) == 55, "Hardmode damage");
NPC.downedMechBossAny = true;
Check(Fer.DefenseDamage(150) == 80, "Mechs");
NPC.downedPlantBoss = true;
Check(Fer.DefenseDamage(150) == 100, "Plantera");
NPC.downedGolemBoss = true;
Check(Fer.DefenseDamage(150) == 120, "Golem");
NPC.downedMoonlord = true;
Check(Fer.DefenseDamage(150) == 150 && Fer.DefenseDamage(195) == 195, "Peak damage");

for (int i = 0; i < Main.maxNPCs; i++)
    Main.npc[i] = (NPC)RuntimeHelpers.GetUninitializedObject(typeof(NPC));
NPC boss = Main.npc[0];
boss.realLife = -1;
boss.lifeMax = 100; // Do not accidentally pass every exclusion as a harmless critter.
boss.active = true;
foreach (int type in new[] { 13, 14, 15, NPCID.TheDestroyer, NPCID.TheDestroyerBody, NPCID.TheDestroyerTail })
{
    boss.type = type;
    Check(StarKnotBossSystem.Blocked && !FerKalton.IsValidNonBossTarget(boss), "Boss segment " + type);
}
boss.type = NPCID.BlueSlime;
NPCID.Sets.ShouldBeCountedAsBoss[boss.type] = true;
Check(StarKnotBossSystem.Blocked && !FerKalton.IsValidNonBossTarget(boss), "Set-only boss");
NPCID.Sets.ShouldBeCountedAsBoss[boss.type] = false;
Check(!StarKnotBossSystem.Blocked, "Ordinary enemy");

var child = new FerDrowsyGlobalNPC();
typeof(NPC).GetField("_globals", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(boss, new GlobalNPC[] { child });
var template = new FerDrowsyGlobalNPC();
typeof(GlobalType<GlobalNPC>).GetProperty("PerEntityIndex").SetValue(template, (short)0);
ContentInstance.Register(template);
Check(FerKalton.IsValidNonBossTarget(boss), "Slime still counted");
foreach (int invalidType in new[] { -1, NPCID.None, NPCID.Sets.ShouldBeCountedAsBoss.Length, int.MaxValue })
{
    boss.type = invalidType;
    Check(!FerKalton.IsValidNonBossTarget(boss), "Unknown target type " + invalidType);
}
foreach (var (type, style) in new[] {
    (NPCID.SkeletronHand, 0), (NPCID.GolemFistLeft, 0), (NPCID.MoonLordHand, 0),
    (NPCID.MartianSaucerCannon, (int)NPCAIStyleID.Rider), (NPCID.PirateShipCannon, (int)NPCAIStyleID.Rider),
    (NPCID.CultistDragonBody3, (int)NPCAIStyleID.Worm), (NPCID.AncientDoom, (int)NPCAIStyleID.AncientDoom) })
{
    boss.type = type;
    boss.aiStyle = style;
    Check(!FerKalton.IsValidNonBossTarget(boss), "Detached boss part " + type);
}
boss.type = NPCID.BlueSlime;
boss.aiStyle = NPCAIStyleID.FaceClosestPlayer;
boss.realLife = 1;
Main.npc[1].type = NPCID.BlueSlime;
Main.npc[1].boss = true;
Check(!FerKalton.IsValidNonBossTarget(boss), "Linked mod boss");
boss.realLife = -1;
child.OnSpawn(boss, new EntitySource_Parent(Main.npc[1]));
Check(child.BossChild && boss.netUpdate && !FerKalton.IsValidNonBossTarget(boss), "Independent boss child");
typeof(NPC).GetField("_globals", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(boss, new GlobalNPC[] { new FerDrowsyGlobalNPC() });

var replica = new FerDrowsyGlobalNPC();
void SyncSleep(FerDrowsyGlobalNPC source)
{
    using var bytes = new MemoryStream();
    using var output = new BinaryWriter(bytes);
    var bits = new BitWriter();
    source.SendExtraAI(boss, bits, output);
    var offset = bytes.Position;
    bits.Flush(output);
    using var input = new BinaryReader(bytes);
    bytes.Position = offset;
    var flags = new BitReader(input);
    bytes.Position = 0;
    replica.ReceiveExtraAI(boss, flags, input);
    Check(bytes.Position == offset && flags.BitsRead == flags.MaxBits && replica.BossChild == source.BossChild &&
        replica.DrowsyTimer == source.DrowsyTimer, "Sleep sync symmetry");
}
SyncSleep(child);
foreach (int remaining in new[] { 108, 41, 9, 1, 0 })
    SyncSleep(new FerDrowsyGlobalNPC { DrowsyTimer = remaining });

var fer = new Fer();
var dialogue = new FerDialoguePortraitSystem();
const string greeting = "Hi there!";
var visibleChars = typeof(FerDialoguePortraitSystem).GetField("visibleCharCount", BindingFlags.Instance | BindingFlags.NonPublic);
dialogue.AdvanceTypewriter(greeting, true);
dialogue.AdvanceTypewriter(greeting, false);
Check((float)visibleChars.GetValue(dialogue) == 3f, "Partial line");
var menuHost = typeof(FerDialoguePortraitSystem).GetField("airdropHost", BindingFlags.Instance | BindingFlags.NonPublic);
menuHost.SetValue(dialogue, fer);
for (int tick = 0; tick < 600; tick++)
    dialogue.AdvanceTypewriter(greeting, false);
Check((float)visibleChars.GetValue(dialogue) == 3f, "Pause behind the menu");
menuHost.SetValue(dialogue, null);
dialogue.AdvanceTypewriter(greeting, false);
Check((float)visibleChars.GetValue(dialogue) == 6f, "Resume at the same character");
typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(fer, Main.npc[2]);
typeof(NPC).GetProperty("ModNPC").SetValue(Main.npc[2], fer);
Main.npc[2].active = true;
typeof(Fer).GetProperty("Defending", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(fer, true);
var nested = new FerDrowsyGlobalNPC { DrowsyTimer = 9, SourceFerWhoAmI = 2 };
var guard = typeof(FerDrowsyGlobalNPC).GetField("wakeBurstInProgress", BindingFlags.Static | BindingFlags.NonPublic);
guard.SetValue(null, true);
boss.netUpdate = false;
nested.HitEffect(boss, default);
Check(nested.DrowsyTimer == 0 && boss.netUpdate && (bool)guard.GetValue(null), "Nested hit wakes without another burst");
guard.SetValue(null, false);
foreach (byte retreat in new byte[] { 0, 1, 2 })
{
    typeof(Fer).GetField("retreatState", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(fer, retreat);
    string shop = null;
    fer.OnChatButtonClicked(true, ref shop);
    Check((shop == Fer.ShopName) == (retreat == 0) && fer.CanAirdrop == (retreat == 0), "Retreat services");
}
typeof(Fer).GetField("retreatState", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(fer, (byte)0);
Main.npc[2].type = NPCID.Guide;
Main.npc[2].townNpcVariationIndex = 1;
int projectile = 1, delay = 0, damage = 150;
float knockback = 6;
fer.TownNPCAttackStrength(ref damage, ref knockback);
fer.TownNPCAttackProj(ref projectile, ref delay);
Check(fer.CanShop && !fer.CanAirdrop && damage == 0 && projectile == ProjectileID.None, "Shimmer services and shot");
Main.npc[2].active = false;

Check(Fer.MoodFor("Day_1", 0, false, false) == FerPortraitMood.Smile &&
    Fer.MoodFor("Night_1", 0, false, false) == FerPortraitMood.Sleepy &&
    Fer.MoodFor("Annoyed_2", 0, false, false) == FerPortraitMood.Annoyed &&
    Fer.MoodFor("PreMoonLord_1", 0, false, false) == FerPortraitMood.Serious &&
    Fer.MoodFor("", 0, true, true) == FerPortraitMood.Serious &&
    Fer.MoodFor("", 0, true, false) == FerPortraitMood.Shimmer &&
    Fer.MoodFor("", 1, false, false) == FerPortraitMood.Suitcase &&
    Fer.MoodFor("", 2, true, true) == FerPortraitMood.Quilt, "Portrait routing");
foreach (string aside in new[] { "（巴纳比先生：嗯。）", "(Mr. Barnaby: Quite.)" })
{
    var parts = FerDialoguePortraitSystem.SplitSpeakers("Before. " + aside + " After.");
    Check(parts.Length == 3 && parts[1] == aside && parts[2] == "After.", "Happiness speaker split");
}
foreach (float ui in new[] { 1f, 1.5f, 2f, 3f, 5f })
foreach (int height in new[] { 232, 284, 470, 890 })
foreach (float ease in new[] { 0f, .35f, 1f })
{
    int w = (int)(800 / ui), h = (int)(600 / ui);
    var (panel, scale) = FerDialoguePortraitSystem.FitPanel(w, h, 668, height, height == 284, ease);
    Check(panel.Left > 0 && panel.Top > 0 && (panel.Right + 10) * scale <= w &&
        (panel.Bottom + 12) * scale <= h, "D-08 viewport, slide and shadow");
}
Console.WriteLine("PASS Fer services, moods, D-08, boss ancestry, wake guard and remaining ticks");

var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
player.mount = new Mount();
player.grappling = [-1];
player.controlRight = true;
player.runAcceleration = 0.08f;
var knot = new InertiaStarKnotPlayer { Equipped = true };
typeof(ModType<Player, ModPlayer>).GetProperty("Entity").SetValue(knot, player);
void Move()
{
    player.maxRunSpeed = player.accRunSpeed = 3;
    knot.PostUpdateRunSpeeds();
}
Move();
Check(player.velocity.X == 3, "Instant start");
player.velocity.Y = 2;
player.controlLeft = true;
player.controlRight = false;
Move();
Check(player.velocity.X == -3, "Air turn");
for (int i = 2; i < 60; i++)
    Move();
var fall = PlayerDeathReason.ByOther(0);
Check(player.maxRunSpeed > 3.35f && knot.ImmuneTo(fall, 0, true) &&
    !knot.ImmuneTo(PlayerDeathReason.ByOther(5), 0, true), "Rhythm / fall only");
boss.boss = true;
Check(!knot.ImmuneTo(fall, 0, true), "Boss at impact");
knot.PreUpdateMovement();
Check(player.maxRunSpeed == 3 && player.accRunSpeed == 3 && Math.Abs(player.velocity.X) <= 3, "Boss cleanup");
boss.active = false;
Move();
Check(!knot.ImmuneTo(fall, 0, true), "No retained rhythm");
Main.netMode = NetmodeID.MultiplayerClient;
var state = new StarKnotBossSystem();
using (var input = new BinaryReader(new MemoryStream([1])))
    state.NetReceive(input);
Check(StarKnotBossSystem.Blocked, "Distant boss on join");
state.ClearWorld();
Check(!StarKnotBossSystem.Blocked, "World switch");
StarKnotGlintTests.Run(state, boss);

// Run the real packet dispatcher with a simulated connection in the gap
// between WorldData (state 3) and the first fully joined tick (state 10).
var mod = new FracturedRefrain.FracturedRefrain();
typeof(Mod).GetField("netID", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(mod, (short)0);
typeof(ModNet).GetField("netMods", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, new Mod[] { mod });
typeof(ModType).GetProperty("Mod").SetValue(state, mod);
state.Load();
var book = new SilverJugReceipts();
book.Load();
for (int i = 0; i < Main.maxPlayers; i++)
    Main.player[i] = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
// ModPacket.Send also visits slot 255 when broadcasting.
for (int i = 0; i < 256; i++)
{
    Netplay.Clients[i] = new RemoteClient { Id = i, State = 0, Socket = new Capture() };
    NetMessage.buffer[i] = new MessageBuffer();
}
var joiner = Netplay.Clients[0];
var capture = (Capture)joiner.Socket;
static int Dispatch(byte[] frame)
{
    using var stream = new MemoryStream(frame) { Position = 4 };
    using var reader = new BinaryReader(stream);
    PacketHandler.Handle(reader, Main.netMode == NetmodeID.Server ? 0 : 256);
    return (int)stream.Position - 4;
}
foreach (bool active in new[] { true, false })
{
    Main.netMode = NetmodeID.Server;
    joiner.State = 9;
    boss.active = active;
    state.PostUpdateEverything();
    capture.Frame = null;
    joiner.State = 10;
    state.PostUpdateEverything();
    byte[] frame = capture.Frame;
    Check(frame is { Length: 6 } && frame[4] == 194 && frame[5] == (active ? 1 : 0), "Late admission snapshot");
    capture.Frame = null;
    state.PostUpdateEverything();
    Check(capture.Frame == null, "No repeated snapshot");
    Main.netMode = NetmodeID.MultiplayerClient;
    boss.active = false;
    using (var stale = new BinaryReader(new MemoryStream([(byte)(active ? 0 : 1)])))
        state.NetReceive(stale);
    Check(StarKnotBossSystem.Blocked != active, "Stale WorldData");
    Dispatch(frame);
    Check(StarKnotBossSystem.Blocked == active, "Late admission correction");
    Dispatch([6, 0, 250, 0, 194, 2]);
    Check(StarKnotBossSystem.Blocked == active, "Invalid boolean rejected");
}

// Zero credentials ensure these probes cannot apply any transfer. A rejected
// frame consumes only its ID, while an admitted frame reads the full payload.
static int Probe(byte id, int size)
{
    var frame = new byte[size + 4];
    frame[0] = (byte)frame.Length;
    frame[2] = 250;
    frame[4] = id;
    return Dispatch(frame);
}
Check((byte)PacketType.SilverJugTransfer == 195 && (byte)PacketType.SilverJugResult == 196, "Jug IDs");
Main.netMode = NetmodeID.Server;
joiner.State = 9;
Check(Probe(195, 27) == 1, "Unadmitted jug sender");
var pendingTermination = typeof(RemoteClient).GetProperty(nameof(RemoteClient.PendingTermination));
foreach ((byte id, int size) in new (byte, int)[] { (1, 2), (2, 1), (3, 5), (4, 5), (5, 5), (7, 10), (12, 1) })
{
    joiner.State = 9;
    Check(Probe(id, size) == 1, $"Joining player request {id}");
    joiner.State = 10;
    pendingTermination.SetValue(joiner, true);
    Check(Probe(id, size) == 1, $"Disconnecting player request {id}");
    pendingTermination.SetValue(joiner, false);
    // Empty player/NPC slots prevent any gameplay after decoding.
    if (size > 1) Check(Probe(id, size) == size, $"Admitted request {id}");
}
joiner.State = 10;
Check(Probe(145, 27) == 1 && Probe(196, 19) == 1 && Probe(195, 26) == 1 &&
    Probe(195, 28) == 1 && Probe(195, 27) == 27, "Jug transfer registration, direction and length");
Main.netMode = NetmodeID.MultiplayerClient;
Check(Probe(146, 19) == 1 && Probe(195, 27) == 1 && Probe(196, 18) == 1 &&
    Probe(196, 20) == 1 && Probe(196, 19) == 19, "Jug result registration, direction and length");
PacketHandler.Clear();
Check(Probe(196, 19) == 1, "Jug handler unload");

foreach (bool pour in new[] { false, true })
{
    var jug = new SilverJug { World = Guid.NewGuid(), Receipt = Guid.NewGuid() };
    var item = new TagCompound();
    jug.SaveData(item);
    var loaded = new SilverJug();
    loaded.LoadData(item);
    Check(!loaded.CanUseItem(player) && loaded.Receipt == jug.Receipt && loaded.World == jug.World, "Sealed jug");
    SilverJugReceipts.Commit(jug.Receipt, pour);
    var world = new TagCompound();
    book.SaveWorldData(world);
    book.ClearWorld();
    book.LoadWorldData(world);
    for (int i = 0; i < 3; i++)
        Check(SilverJugReceipts.TryGet(jug.Receipt, out bool direction) && direction == pour, "Receipt retry");
    SilverJugReceipts.Acknowledge(jug.Receipt);
    Check(!SilverJugReceipts.TryGet(jug.Receipt, out _), "Settled receipt");
}

// The game normally registers these serializers during mod loading.
var addSerializer = typeof(TagSerializer).GetMethod("AddSerializer", BindingFlags.NonPublic | BindingFlags.Static);
foreach (TagSerializer serializer in new TagSerializer[] { new BoolTagSerializer(), new RectangleSerializer(), new Point16Serializer() })
    addSerializer.Invoke(null, [serializer]);
Main.maxTilesX = 4200;
Main.maxTilesY = 1200;
Main.netMode = NetmodeID.Server;
var library = new GrandLibraryWorldSystem();
static TagCompound LibrarySaveLayout(int height = 184) => new()
{
    ["HasLibrary"] = true,
    ["DownedBlankNotebook"] = true,
    ["LibraryCoresStocked"] = true,
    ["SurfaceBounds"] = new Rectangle(68, 64, 65, 37),
    ["VaultBounds"] = new Rectangle(18, 114, 164, height),
    ["BookshelfOrigin"] = new Point16(98, 96),
    ["EaselOrigin"] = new Point16(99, 114 + height - 50),
    ["BookshelfOpen"] = true
};
byte[] Snapshot()
{
    using var bytes = new MemoryStream();
    library.NetSend(new BinaryWriter(bytes));
    return bytes.ToArray();
}
void Receive(byte[] snapshot)
{
    using var input = new BinaryReader(new MemoryStream(snapshot));
    library.NetReceive(input);
    Check(input.BaseStream.Position == snapshot.Length, "Consume entire library segment");
}
foreach (int height in new[] { 126, 184 })
{
    var saved = LibrarySaveLayout(height);
    library.LoadWorldData(saved);
    Check(GrandLibraryWorldSystem.HasLibrary && GrandLibraryWorldSystem.LibraryShellIntact, "Old hall default");
    byte[] snapshot = Snapshot();
    Check(snapshot.Length == 28, "Library wire length");
    library.ClearWorld();
    Receive(snapshot);
    Check(GrandLibraryWorldSystem.HasLibrary && GrandLibraryWorldSystem.VaultBounds.Height == height &&
        GrandLibraryWorldSystem.BookshelfOpen && GrandLibraryWorldSystem.DownedBlankNotebook, "Old and current vaults");
    snapshot[1] = snapshot[2] = 255; // hall X = -1
    Receive(snapshot);
    Check(!GrandLibraryWorldSystem.HasLibrary && GrandLibraryWorldSystem.DownedBlankNotebook, "Bad remote hall");
}
// These mutations all fit the world and still contain the furniture. A larger
// vault used to let the demolition tool erase unrelated builds inside it.
var tool = new GrandLibraryBuilderTool();
var heldTool = new Item { type = ItemID.Count, stack = 1 };
typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(tool, heldTool);
ContentInstance.Register(tool);
var builder = Main.player[0];
builder.active = true;
builder.inventory = [heldTool];
Check(builder.HeldItem.type == ModContent.ItemType<GrandLibraryBuilderTool>(), "Builder holding tool");
// IDs 2 and 12 have no payload. Observe the spar world check and the no-hall
// response instead of relying on stream position. Neither can change this world.
library.ClearWorld();
var travel = new SparWorldProbe();
ShatteredFirmamentSystem.Travel = travel;
foreach (var (connectionState, pending, admitted) in new[] { (9, false, false), (10, true, false), (10, false, true) })
{
    joiner.State = connectionState;
    pendingTermination.SetValue(joiner, pending);
    travel.Checked = false;
    Probe(2, 1);
    Check(travel.Checked == admitted, $"Spar dispatch {connectionState}/{pending}");
    capture.Frame = null;
    Probe(12, 1);
    Check(admitted ? capture.Frame != null && System.Text.Encoding.UTF8.GetString(capture.Frame)
        .Contains(GrandLibraryWorldSystem.TextKey + "None") : capture.Frame == null,
        $"Clear dispatch {connectionState}/{pending}");
}
ShatteredFirmamentSystem.Travel = null;
Console.WriteLine("PASS spar and clear dispatch on join, pending termination and admission");

foreach ((string field, int component, short value) in new (string, int, short)[]
{
    ("VaultBounds", 2, 1640), ("VaultBounds", 3, 984),
    ("VaultBounds", 2, 165), ("VaultBounds", 3, 185),
    ("VaultBounds", 0, 19), ("VaultBounds", 1, 115),
    ("SurfaceBounds", 2, 66), ("SurfaceBounds", 3, 38),
    ("SurfaceBounds", 0, 67), ("SurfaceBounds", 1, 63),
    ("BookshelfOrigin", 0, 99), ("BookshelfOrigin", 1, 95),
    ("EaselOrigin", 0, 100), ("EaselOrigin", 1, 247)
})
{
    string label = $"{field}[{component}]={value}";
    var damaged = LibrarySaveLayout();
    library.LoadWorldData(damaged);
    byte[] snapshot = Snapshot();
    int offset = field switch { "SurfaceBounds" => 1, "VaultBounds" => 9, "BookshelfOrigin" => 17, _ => 21 };
    System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(snapshot.AsSpan(offset + component * 2), value);
    if (field is "SurfaceBounds" or "VaultBounds")
    {
        var r = damaged.Get<Rectangle>(field);
        int[] parts = [r.X, r.Y, r.Width, r.Height];
        parts[component] = value;
        damaged[field] = new Rectangle(parts[0], parts[1], parts[2], parts[3]);
    }
    else
    {
        var point = damaged.Get<Point16>(field);
        damaged[field] = component == 0 ? new Point16(value, point.Y) : new Point16(point.X, value);
    }
    library.LoadWorldData(damaged);
    Check(GrandLibraryWorldSystem.LayoutUnavailable && !GrandLibraryWorldSystem.HasLibrary &&
        GrandLibraryWorldSystem.ShaftBounds.IsEmpty && Snapshot() is [0, 1], "Reject saved " + label);
    Check(!GrandLibraryWorldSystem.TryBuild(builder, 500, 200) &&
        !GrandLibraryWorldSystem.TryClear(builder), "Refuse build and clear " + label);
    var retained = new TagCompound();
    library.SaveWorldData(retained);
    Check(retained.ToString() == damaged.ToString(), "Keep source " + label);
    Main.netMode = NetmodeID.MultiplayerClient;
    library.ClearWorld();
    Receive(snapshot);
    Check(!GrandLibraryWorldSystem.HasLibrary && GrandLibraryWorldSystem.DownedBlankNotebook &&
        GrandLibraryWorldSystem.ShaftBounds.IsEmpty && GrandLibraryWorldSystem.VaultBounds.IsEmpty,
        "Reject remote " + label);
    Main.netMode = NetmodeID.Server;
}
// A save interrupted just after the presence flag must never attempt housing.
var guide = Main.npc[0];
guide.type = NPCID.Guide;
guide.active = guide.homeless = true;
library.LoadWorldData(new TagCompound { ["HasLibrary"] = true });
for (int tick = 0; tick < 601; tick++) library.PostUpdateWorld();
Check(!GrandLibraryWorldSystem.HasLibrary && guide.homeless && GrandLibraryWorldSystem.LayoutUnavailable &&
    !GrandLibraryWorldSystem.TryBuild(builder, 500, 200) && !GrandLibraryWorldSystem.TryClear(builder),
    "Presence flag alone blocks housing and tools");
var partialSave = new TagCompound();
library.SaveWorldData(partialSave);
library.LoadWorldData(partialSave);
Check(partialSave.GetBool("HasLibrary") && !partialSave.ContainsKey("SurfaceBounds") &&
    GrandLibraryWorldSystem.LayoutUnavailable, "Incomplete save stays quarantined");
foreach (string key in new[] { "SurfaceBounds", "VaultBounds", "BookshelfOrigin", "EaselOrigin" })
    partialSave[key] = LibrarySaveLayout(126)[key];
library.LoadWorldData(partialSave);
Check(GrandLibraryWorldSystem.HasLibrary && !GrandLibraryWorldSystem.LayoutUnavailable,
    "Repaired old hall is available");
guide.active = builder.active = false;
foreach (Action<TagCompound> corrupt in new Action<TagCompound>[]
{
    t => t.Remove("HasLibrary"),
    t => t.Remove("SurfaceBounds"),
    t => t.Remove("VaultBounds"),
    t => t["SurfaceBounds"] = new Rectangle(int.MaxValue, 64, 65, 37),
    t => t["VaultBounds"] = new Rectangle(18, 114, 164, int.MaxValue),
    t => t["VaultBounds"] = new Rectangle(18, 114, -1, 126),
    t => t["SurfaceBounds"] = "wrong type",
    t => t["BookshelfOrigin"] = new Point16(4198, 96),
    t => t["EaselOrigin"] = new Point16(99, 1199),
    t => t["BookshelfOrigin"] = new Point16(130, 96), // partial shelf outside hall
    t => t["EaselOrigin"] = new Point16(99, 296), // partial easel outside vault
    t => t.Remove("BookshelfOrigin"),
    t => t.Remove("EaselOrigin")
})
{
    var damaged = LibrarySaveLayout();
    corrupt(damaged);
    library.LoadWorldData(damaged);
    Check(GrandLibraryWorldSystem.LayoutUnavailable && !GrandLibraryWorldSystem.HasLibrary &&
        GrandLibraryWorldSystem.SurfaceBounds.IsEmpty && GrandLibraryWorldSystem.VaultBounds.IsEmpty &&
        !GrandLibraryWorldSystem.BuildGrandLibrary(500, 200, force: true), "Unsafe layout stays offline");
    for (int tick = 0; tick < 601; tick++) library.PostUpdateWorld();
    var retained = new TagCompound();
    library.SaveWorldData(retained);
    Check(retained.GetBool("HasLibrary") == damaged.GetBool("HasLibrary") && retained.GetBool("DownedBlankNotebook") &&
        retained.GetBool("LibraryCoresStocked") && retained.GetBool("BookshelfOpen") &&
        retained.ToString() == damaged.ToString(), "Preserve incomplete source records");
    Check(Snapshot() is [0, 1], "Bad layout uses no-hall wire format with progression");
}
var washbasin = new LibraryWashbasin();
washbasin.LoadWorldData(new TagCompound { ["LibraryWashbasinChecked"] = true });
washbasin.PostWorldLoad();
var sinkSave = new TagCompound();
washbasin.SaveWorldData(sinkSave);
Check(sinkSave.GetBool("LibraryWashbasinChecked") && !sinkSave.GetBool("LibraryWashbasinFitted"), "No sink migration");
var incomplete = LibrarySaveLayout();
incomplete.Remove("SurfaceBounds");
incomplete.Remove("DownedBlankNotebook");
library.LoadWorldData(incomplete);
Main.netMode = NetmodeID.SinglePlayer;
GrandLibraryWorldSystem.MarkNotebookDowned();
var recovered = new TagCompound();
library.SaveWorldData(recovered);
recovered["SurfaceBounds"] = new Rectangle(68, 64, 65, 37);
library.LoadWorldData(recovered);
Check(GrandLibraryWorldSystem.HasLibrary && GrandLibraryWorldSystem.DownedBlankNotebook, "Recover hall with new kill");
library.LoadWorldData(new TagCompound { ["DownedBlankNotebook"] = true });
Check(!GrandLibraryWorldSystem.LayoutUnavailable && Snapshot() is [0, 1], "No-hall world after bad save");
// Wrong-type flags must survive a second load independently of valid progress.
const string killKey = "DownedBlankNotebook", stockKey = "LibraryCoresStocked";
const string checkedKey = "LibraryWashbasinChecked", fittedKey = "LibraryWashbasinFitted";
Main.dayTime = false; // No new archivist spawns during the stocking pass.
void RunStockCheck()
{
    for (int tick = 0; tick < 600; tick++) library.PostUpdateWorld();
}
var stockState = typeof(GrandLibraryWorldSystem).GetField("stocked", BindingFlags.NonPublic | BindingFlags.Instance);
foreach (string key in new[] { stockKey, killKey })
{
    var damaged = LibrarySaveLayout();
    damaged[key] = "unreadable";
    for (int pass = 0; pass < 2; pass++)
    {
        library.LoadWorldData(damaged);
        RunStockCheck();
        Check(GrandLibraryWorldSystem.HasLibrary && GrandLibraryWorldSystem.DownedBlankNotebook == (key != killKey) &&
            (bool)stockState.GetValue(library) == (key != stockKey), "Read flags independently " + key);
        damaged = new TagCompound();
        library.SaveWorldData(damaged);
        Check(damaged.GetString(key) == "unreadable" && damaged.GetBool(key == killKey ? stockKey : killKey),
            "Preserve wrong-type flag and valid progress " + key);
    }
    if (key == killKey)
    {
        GrandLibraryWorldSystem.MarkNotebookDowned();
        var victory = new TagCompound();
        library.SaveWorldData(victory);
        library.LoadWorldData(victory);
        Check(GrandLibraryWorldSystem.DownedBlankNotebook, "Actual kill supersedes unreadable flag");
    }
}
var unstocked = LibrarySaveLayout(126);
unstocked.Remove(stockKey);
unstocked.Remove(killKey);
library.LoadWorldData(unstocked);
RunStockCheck();
var stockedSave = new TagCompound();
library.SaveWorldData(stockedSave);
Check(stockedSave.GetBool(stockKey) && !stockedSave.GetBool(killKey), "Missing flags permit ordinary first stock");
library.LoadWorldData(LibrarySaveLayout()); // A current-size hall would otherwise migrate the basin.
foreach (string key in new[] { checkedKey, fittedKey })
{
    var damaged = new TagCompound { [checkedKey] = true, [fittedKey] = false };
    damaged[key] = "unreadable";
    for (int pass = 0; pass < 2; pass++)
    {
        washbasin.ClearWorld();
        washbasin.LoadWorldData(damaged);
        washbasin.PostWorldLoad();
        var nextSave = new TagCompound();
        washbasin.SaveWorldData(nextSave);
        Check(nextSave.ToString() == damaged.ToString(), "Basin migration stays suspended " + key);
        damaged = nextSave;
    }
}
library.LoadWorldData(LibrarySaveLayout(126));
washbasin.ClearWorld();
washbasin.LoadWorldData(new TagCompound());
washbasin.PostWorldLoad();
var cleanSink = new TagCompound();
washbasin.SaveWorldData(cleanSink);
Check(cleanSink.GetBool(checkedKey) && cleanSink.GetBool(fittedKey), "Missing basin flags in next world");
Console.WriteLine("PASS both vault generations, in-world corrupt layouts, housing, tools, four malformed flags and recovery");
var reopened = LibrarySaveLayout();
reopened["LibraryShellIntact"] = false;
library.LoadWorldData(reopened);
Check(GrandLibraryWorldSystem.HasLibrary && !GrandLibraryWorldSystem.LibraryShellIntact, "Respect old exterior flag");
Check(GrandLibraryWorldSystem.HallTile(67, 98, TileID.OpenDoor) &&
    GrandLibraryWorldSystem.HallTile(132, 97, TileID.ClosedDoor) &&
    GrandLibraryWorldSystem.HallTile(90, 88, TileID.Platforms) &&
    GrandLibraryWorldSystem.HallWall(90, 89) &&
    !GrandLibraryWorldSystem.HallTile(92, 97, TileID.Tables) &&
    !GrandLibraryWorldSystem.HallTile(100, 115, TileID.WoodBlock), "Hall boundary");
foreach ((int x, int y, int type) in new[] {
    (100, 64, (int)TileID.GrayBrick), (132, 72, (int)TileID.WoodBlock),
    (68, 91, (int)TileID.WoodBlock), (118, 90, (int)TileID.Platforms),
    (78, 80, (int)TileID.Platforms), (105, 100, (int)TileID.GrayBrick) })
    Check(GrandLibraryWorldSystem.HallTile(x, y, type) &&
        !GrandLibraryWorldSystem.HallTile(x, y, TileID.Dirt), "Original structure vs legacy patch");
Console.WriteLine("PASS bell, wave thresholds, progression, boss segments, movement, late join, jug protocol/recovery and hall");

sealed class SparWorldProbe : IFirmamentTravel
{
    public bool Checked;
    public bool InMainWorld { get { Checked = true; return false; } }
    public bool InFirmament => false;
    public void Enter(int player) => throw new NotSupportedException();
    public void Exit() => throw new NotSupportedException();
}

sealed class Capture : ISocket
{
    public byte[] Frame;
    public bool IsConnected() => true;
    public void AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state = null) =>
        Frame = data[offset..(offset + size)];
    public void Close() { }
    public void Connect(Terraria.Net.RemoteAddress address) => throw new NotSupportedException();
    public void AsyncReceive(byte[] data, int offset, int size, SocketReceiveCallback callback, object state = null) => throw new NotSupportedException();
    public bool IsDataAvailable() => false;
    public void SendQueuedPackets() { }
    public bool StartListening(SocketConnectionAccepted callback) => false;
    public void StopListening() { }
    public Terraria.Net.RemoteAddress GetRemoteAddress() => null;
}
