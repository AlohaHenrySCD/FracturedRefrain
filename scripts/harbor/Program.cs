// Exercise the production generators, movement and voyage code without a graphics device.
// This is an offline SDK test. No local worlds, sockets, workshop or live server are used.
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.Tiles.ShamanGrove;
using FracturedRefrain.Content.Walls.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using Terraria.WorldBuilding;

static void Require(bool ok, string problem)
{
    if (!ok)
        throw new InvalidOperationException(problem);
}

const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
Terraria.Program.SavePath = AppContext.BaseDirectory;
Main.netMode = NetmodeID.SinglePlayer;
Main.dedServ = true;
Main.rand = new Terraria.Utilities.UnifiedRandom(373);
WorldGen.gen = true;
var starSea = new StarSeaSubworld();
Main.maxTilesX = starSea.Width;
Main.maxTilesY = starSea.Height;
Lang.InitializeLegacyLocalization();
TileObjectData.Initialize();
Framing.Initialize();
Main.SceneMetrics = new SceneMetrics();
Main.myPlayer = 254;
Array.Fill(Main.player, (Player)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Player)));
Array.Fill(Main.npc, (NPC)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(NPC)));
Array.Fill(Main.projectile, new Projectile());
Array.Fill(Main.dust, new Dust());

// In a regular game ModLoader initializes these tables before WorldGen.
foreach (Type loader in new[] { typeof(TileLoader), typeof(WallLoader), typeof(BuffLoader) })
    foreach (var field in loader.GetFields(Hidden))
        if (field.Name.StartsWith("Hook") && field.FieldType.IsArray)
            field.SetValue(null, Array.CreateInstance(field.FieldType.GetElementType(), 0));
foreach (string method in new[] { "Initialize_TileAndNPCData1", "Initialize_TileAndNPCData2" })
    typeof(Main).GetMethod(method, Hidden).Invoke(null, null);
typeof(TagSerializer).GetMethod("AddSerializer", Hidden).Invoke(null, [new BoolTagSerializer()]);
ContentInstance.Register(new HarborPlayer());
var travelerTemplate = new FirmamentTraveler();
typeof(ModPlayer).GetProperty("Index").SetValue(travelerTemplate, (ushort)1);
ContentInstance.Register(travelerTemplate);
var groveTemplate = new GrovePlayer();
typeof(ModPlayer).GetProperty("Index").SetValue(groveTemplate, (ushort)2);
ContentInstance.Register(groveTemplate);
var steelTemplate = new SteelPlayer();
typeof(ModPlayer).GetProperty("Index").SetValue(steelTemplate, (ushort)3);
ContentInstance.Register(steelTemplate);
var prism = new FirmamentDebugPrism();
typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(prism, new Item { type = ItemID.Count });
ContentInstance.Register(prism);
HarborFixtures.Register();

static HarborPlayer MakePlayer(int slot)
{
    var player = new Player { active = true, whoAmI = slot };
    Main.player[slot] = player;
    var visit = new HarborPlayer();
    ModPlayer[] mods = [visit, new FirmamentTraveler(), new GrovePlayer(), new SteelPlayer()];
    foreach (ModPlayer mod in mods)
        typeof(ModType<Player, ModPlayer>).GetProperty("Entity").SetValue(mod, player);
    typeof(Player).GetField("modPlayers", BindingFlags.NonPublic | BindingFlags.Instance)
        .SetValue(player, mods);
    return visit;
}

var system = new HarborSystem();
system.ClearWorld();
var travel = new Travel();
HarborMap.Travel = travel;
ShatteredFirmamentSystem.Travel = travel;
var sky = new ShatteredFirmamentSystem();
var a = MakePlayer(0);
Main.gameMenu = false;
a.Player.position.Y = 760;
sky.PostUpdateEverything();
Require(travel.Entries == 0, "Sealed sky");
ShatteredFirmamentSystem.FirmamentShattered = true;
a.Player.position.Y = 761;
sky.PostUpdateEverything();
Require(travel.Entries == 0, "Below the rift");
a.Player.position.Y = 760;
sky.PostUpdateEverything();
Require(travel.Entries == 1 && travel.Slot == 0 && HarborMap.Active, "Sky must lead straight to Star Sea");
NeonTests.RegisterTiles();
foreach (GenPass pass in starSea.Tasks)
    pass.Apply(new GenerationProgress(), null);
WorldGen.gen = false;
NeonTests.VerifyMap();
WorldGen.Hooks.Initialize();
WorldGen.Hooks.WorldLoaded();
WorldGen.mysticLogsEvent.StartNight();
Require((Main.maxTilesX, Main.maxTilesY) == (8200, 1950) && Main.worldSurface == 1180 &&
    Main.rockLayer == 1462 && Main.rockLayer < Main.UnderworldLayer, "Star Sea dimensions and layers");
var generated = new TagCompound();
system.SaveWorldData(generated);
Require(generated.GetBool("HarborInsetWalls"), "New harbor lacks inset marker");
Require(generated.GetInt("HarborVersion") == 6 && HarborSystem.HasArcade && HarborSystem.CompactQuay && HarborSystem.Terraced && !HarborSystem.ExpandedRooms &&
    HarborMap.Count == 14 && HarborCity.StoreyHeight == 12, "Compact terraced room layout");
var layers = (Main.worldSurface, Main.rockLayer);
Main.worldSurface = 2650;
Main.rockLayer = 2750;
starSea.PostReadFile();
Require((Main.worldSurface, Main.rockLayer) == layers, "Invalid saved Star Sea layers");
WorldGen.Hooks.WorldLoaded();
WorldGen.mysticLogsEvent.StartNight();
WorldGen.RangeFrame(HarborMap.Left - 1, 700, HarborMap.Right + 1, HarborMap.Ground + 1);
WorldGen.RangeFrame(Grove.West, 900, Grove.East, 1120);
WorldGen.RangeFrame(1344, 900, 2368, 1120);
if (args is ["--steel-map", var steelDestination])
{
    SteelPreview.Export(steelDestination);
    return;
}
if (args is ["--grove-map", var groveDestination])
{
    GrovePreview.Export(groveDestination);
    return;
}
if (args is ["--map", var destination])
{
    HarborPreview.Export(destination);
    return;
}
FinishTests.Run(system, starSea);
FurnishingTests.Run(system, starSea);
SeabedTests.Run(a);
Require(StarTide.Submerged(new Vector2(Main.spawnTileX * 16, (Main.spawnTileY - 1) * 16)), "Stranding");
Require((Main.spawnTileX, Main.spawnTileY) == (2756, 1052) && HarborCity.Berth == new Point(3693, 1044),
    "Thousand Sails spawn and berth");
a.OnEnterWorld();
a.Player.Bottom = HarborCity.Berth.ToWorldCoordinates(8, 0);
system.PostUpdatePlayers();
Require(HarborSystem.Near(a.Player, HarborMap.Arrival, 2) && StarTide.Submerged(a.Player.Bottom - Vector2.UnitY),
    "Bed must not override arrival");
a.Player.Bottom = HarborMap.ReturnGate.ToWorldCoordinates(8, 0);
system.PostUpdatePlayers();
HarborSystem.Handle(a.Player, HarborAction.Return, 0);
Require(!HarborMap.Active && travel.Exits == 1, "Shore return gate");
ShatteredFirmamentSystem.Returning = true;
sky.PostUpdateEverything();
Require(a.Player.position.Y == 960 && a.Player.GetModPlayer<FirmamentTraveler>().Cooldown > 0, "Return landing");
a.Player.position.Y = 760;
sky.PostUpdateEverything();
Require(travel.Entries == 1, "Return cooldown");
a.Player.HeldItem.type = prism.Type;
ShatteredFirmamentSystem.UsePrism(a.Player, true);
Require(HarborMap.Active && travel.Entries == 2, "Prism must also enter Star Sea");
for (int i = 0; i < 20; i++)
    a.Player.GetModPlayer<FirmamentTraveler>().PostUpdate();
ShatteredFirmamentSystem.UsePrism(a.Player, true);
Require(!HarborMap.Active && travel.Exits == 2, "Prism return");
Require(!HarborSpawn.InCity(HarborCity.Door(0)), "Only protect Star Sea coordinates");
ShatteredFirmamentSystem.UsePrism(a.Player, true);
Require(travel.Entries == 2, "Prism delay");
travel.Enter(0);
Require(!StarTide.Submerged(new Vector2(4500 * 16, 1060 * 16)) && !Main.tile[4500, 1100].HasTile,
    "Tide outside coast");
Require(HarborMap.Limits(0) == (2400, 4020) && HarborMap.Limits(1) == (288, 1312) &&
    HarborMap.Limits(2) == (5088, 6112) && HarborMap.Loop == 160 && HarborMap.Floor == 1180, "Coast limits");
Require((HarborMap.Left, HarborMap.Right, HarborMap.Ground, HarborMap.Sea) == (2820, 3600, 1044, 1050),
    "Street and sea dimensions");
for (int x = HarborMap.Left; x < HarborMap.PierStart; x++)
    Require(WorldGen.SolidTile(x, HarborMap.Ground) &&
        !Collision.SolidCollision(new Vector2(x * 16, HarborMap.Ground * 16 - 42), 16, 42), $"Main street at {x}");
for (int x = HarborMap.PierStart; x <= HarborMap.PierEnd; x++)
{
    Tile step = Main.tile[x, HarborMap.Ground];
    Require(step.HasUnactuatedTile && step.TileType == TileID.Platforms && step.TileFrameY == 0 &&
        StarTide.Submerged(new Vector2(x * 16, (HarborMap.Sea + 1) * 16)), $"Pier above tide at {x}");
}
// Surface using the actual tide controller and vanilla platform collision.
var swimmer = new StarTidePlayer();
typeof(ModType<Player, ModPlayer>).GetProperty("Entity").SetValue(swimmer, a.Player);
foreach (int landing in new[] { HarborMap.PierStart + 3, HarborMap.PierEnd - 3 })
{
    Player player = a.Player;
    player.Bottom = new Vector2(landing * 16 + 8, StarTide.Surface + 60);
    player.velocity = Vector2.Zero;
    player.gravity = .4f;
    player.controlUp = true;
    for (int tick = 0; tick < 90; tick++)
    {
        player.velocity.Y += player.gravity;
        swimmer.PreUpdateMovement();
        player.velocity = Collision.TileCollision(player.position, player.velocity, player.width, player.height);
        player.position += player.velocity;
    }
    player.controlUp = false;
    Require(player.Bottom.Y >= HarborMap.Ground * 16 && player.Bottom.Y < StarTide.Surface &&
        player.velocity.Y == 0, $"Surfacing by the pier {landing} at {player.Bottom}");
    for (int y = (int)player.Bottom.Y / 16; y > HarborMap.Ground;)
    {
        int next = y - 1;
        while (next > HarborMap.Ground && !Main.tile[landing, next].HasTile)
            next--;
        Require(y - next <= 3 && Main.tile[landing, next].TileType == TileID.Platforms, "Pier jump height");
        y = next;
    }
}
for (int x = HarborMap.PierStart; x < HarborMap.Right + 116; x++)
    Require(Math.Abs(HarborMap.Surface(x) - HarborMap.Surface(x + 1)) <= 1, $"Pier seabed {x}");
for (int region = 0; region <= 2; region++)
{
    var (west, east) = HarborMap.Limits(region);
    int deepest = 0;
    for (int x = west; x < east; x++)
    {
        int bed = HarborMap.Surface(x);
        deepest = Math.Max(deepest, bed - HarborMap.Sea);
        Require(Main.tile[x, bed].HasTile && Main.tile[x, 1179].HasTile &&
            (bed <= HarborMap.Sea || StarTide.Submerged(new Vector2(x * 16 + 8, bed * 16 - 1))), "Seabed");
    }
    Require(deepest == 64 && !Main.tile[west - 1, 1179].HasTile && !Main.tile[east, 1179].HasTile,
        $"Depth or coast edge in region {region}");
}
for (int x = 0; x < Main.maxTilesX; x++)
for (int y = 1180; y < Main.maxTilesY; y++)
    Require(!Main.tile[x, y].HasTile && Main.tile[x, y].WallType == WallID.None, "Reserved terrain");

// Use vanilla collision with only horizontal input, both on the street and inside.
static Vector2 Walk(Vector2 feet, int dir, int frames)
{
    Vector2 position = feet - new Vector2(10, 42);
    Vector2 velocity = Vector2.Zero;
    float speed = 1, offset = 0;
    for (int frame = 0; frame < frames; frame++)
    {
        velocity.X = 3 * dir;
        velocity.Y += .4f;
        if (velocity.Y == .4f)
            Collision.StepDown(ref position, ref velocity, 20, 42, ref speed, ref offset);
        if (velocity.Y >= .4f)
            Collision.StepUp(ref position, ref velocity, 20, 42, ref speed, ref offset, 1, false);
        velocity = Collision.TileCollision(position, velocity, 20, 42);
        position += velocity;
        Vector4 result = Collision.SlopeCollision(position, velocity, 20, 42, .4f);
        position = new(result.X, result.Y);
        velocity = new(result.Z, result.W);
    }
    return position + new Vector2(10, 42);
}

static void CheckSpawn(Point tile, bool city)
{
    int slot = -1;
    HarborSpawn.NaturalSpawns(() => slot = NPC.NewNPC(Entity.GetSource_NaturalSpawn(),
        tile.X * 16 + 8, tile.Y * 16, NPCID.Zombie));
    Require(slot >= 0 && slot < Main.maxNPCs && Main.npc[slot].active != city, $"Natural enemy at {tile}");
    Main.npc[slot].active = false;
}
Array.Fill(NetMessage.buffer, new MessageBuffer());
Array.Fill(Netplay.Clients, new RemoteClient());
var observer = new GroveTests.Inbox();
Netplay.Clients[1] = new RemoteClient { State = 10, Socket = observer };
NetMessage.buffer[1] = new MessageBuffer { broadcast = true };
foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server })
{
    Main.netMode = mode;
    Point street = HarborCity.Door(0);
    int Spawn(int type) => NPC.NewNPC(Entity.GetSource_NaturalSpawn(), street.X * 16 + 8, street.Y * 16, type);
    int existing = Spawn(NPCID.Zombie), bunny = -1, guide = -1, slime = -1;
    HarborSpawn.NaturalSpawns(() =>
    {
        bunny = Spawn(NPCID.Bunny);
        // Offline SDK has no random town name lists.
        guide = 10;
        Main.npc[guide] = new NPC { whoAmI = guide };
        Main.npc[guide].SetDefaults(NPCID.Guide);
        Main.npc[guide].Bottom = street.ToWorldCoordinates(8, 0);
        slime = Spawn(NPCID.BlueSlime);
        Main.npc[slime].SetDefaults(-3);
    });
    Require(Main.npc[existing].active && Main.npc[bunny].active && Main.npc[guide].active && !Main.npc[slime].active,
        "Existing NPC, critter, town NPC and slime variant");
    Main.npc[existing].active = Main.npc[bunny].active = Main.npc[guide].active = false;
    CheckSpawn(new(HarborMap.Left, HarborMap.Ground), true);
    CheckSpawn(new(HarborMap.PierEnd, HarborMap.Ground), true);
    CheckSpawn(new(3156, 828), true);
    CheckSpawn(HarborArcade.Entry, true);
    for (int id = 0; id < HarborMap.Count; id++)
    {
        CheckSpawn(HarborCity.Door(id), true);
        CheckSpawn(HarborCity.Interior(id).Center, true);
    }
    CheckSpawn(new(HarborMap.Left - 1, HarborMap.Ground), false);
    CheckSpawn(new(HarborMap.PierEnd + 1, HarborMap.Ground), false);
    CheckSpawn(new(HarborMap.PierEnd, HarborMap.Sea), false);
    CheckSpawn(new(3156, HarborMap.Ceiling - 1), false);
    CheckSpawn(HarborMap.Landing(1), false);
    CheckSpawn(HarborMap.Landing(2), false);
    CheckSpawn(new(Grove.Center - Grove.Radius - 1, HarborMap.Ground), false);
}
Require(observer.Frames.Count > 0 && observer.Frames.TrueForAll(p => p[2] == MessageID.SyncNPC), "City despawn sync");
NetMessage.buffer[1].broadcast = false;
Main.netMode = NetmodeID.MultiplayerClient;
Main.npc[0].Bottom = HarborCity.Door(0).ToWorldCoordinates(8, 0);
HarborSpawn.NaturalSpawns(() => Main.npc[0].active = true);
Require(Main.npc[0].active, "Client leaves NPC slots to the server");
Main.npc[0].active = false;
Main.netMode = NetmodeID.SinglePlayer;

var walker = MakePlayer(2);
// Waiting on a landing must not consume the flight budget or block vanilla Down.
void CheckDrop(Vector2 feet, int room = -1, byte region = 0, int? ground = null)
{
    walker.ReceiveVisit(room, region, 2);
    Player player = walker.Player;
    player.active = true;
    player.Bottom = feet;
    player.gravity = .4f;
    player.velocity = Vector2.Zero;
    player.grappling[0] = -1;
    player.controlDown = false;
    player.stairFall = false;
    void Tick()
    {
        player.velocity.Y = Math.Min(10, player.velocity.Y + player.gravity);
        walker.PreUpdateMovement();
        player.DryCollision(player.controlDown, false);
        player.SlopingCollision(player.controlDown, false);
    }
    for (int i = 0; i <= walker.FlightBudget; i++)
        Tick();
    Require(player.Bottom == feet && !walker.FlightExhausted, $"Unstable landing {feet}");
    player.controlDown = true;
    for (int i = 0; i < 10; i++)
        Tick();
    Require(player.Bottom.Y > feet.Y + 16 && !walker.FlightExhausted,
        $"Down from {feet / 16} in room {room}: feet {player.Bottom / 16}, exhausted {walker.FlightExhausted}");
    if (ground.HasValue)
    {
        for (int i = 0; i < 300 && player.Bottom.Y < ground * 16; i++)
            Tick();
        Require(player.Bottom.Y == ground * 16, $"Lower floor from {feet / 16} in room {room} ended at {player.Bottom / 16}");
    }
    player.active = false;
}
Require(HarborCity.Flights.Length == 8, "Compact street stairs");
foreach (var (start, floor, dir) in HarborCity.Flights)
{
    Vector2 approach = new(start * 16 + 8 - 40 * dir, floor * 16);
    CheckDrop(Walk(approach, dir, 80));
    Vector2 landing = Walk(approach, dir, 224);
    Require(landing.Y <= (floor - 36) * 16, $"Stair at {start}");
    CheckDrop(landing, ground: floor);
}
CheckDrop(new Point(3156, 828).ToWorldCoordinates(8, 0));
CheckDrop(new Point(3010, HarborMap.Ground - 12).ToWorldCoordinates(8, 0), ground: HarborMap.Ground);
CheckDrop(HarborCity.Berth.ToWorldCoordinates(8, 0));
CheckDrop(new Point(Grove.Center, Grove.Deck).ToWorldCoordinates(8, 0), region: Grove.Region);

foreach (var scene in HarborFacade.Quay)
{
    HarborFacade art = scene.Paint();
    Require(scene.Bounds.Width == art.Width * 2 && scene.Bounds.Height == art.Height * 2 &&
        Array.Exists(art.Pixels, p => p.A == 255), $"Quay scenery at {scene.Bounds}");
}

// These backgrounds are drawn from the same extents as the walkable galleries.
// Verify that the market arch and stair passage actually have transparent openings.
foreach (var art in new[] { HarborFacade.Arcade(true), HarborFacade.Arcade(false), HarborFacade.StairWall() })
{
    Require(art.Height == HarborCity.Tier * 8 && art.Pixels.Length == art.Width * art.Height &&
        Array.Exists(art.Pixels, p => p.A == 255) && Array.Exists(art.Pixels, p => p.A == 0),
        "Terrace arcade and stair cutouts");
}

static void CheckCutaway(int id, Rectangle hall)
{
    Point door = HarborCity.Door(id), entry = HarborCity.Entry(id);
    hall.Offset(door.X - entry.X, door.Y - entry.Y);
    Require(hall == HarborCity.Cutaway(id), $"Cutaway alignment {id}");
}

static void CheckFurniture(int id, Rectangle hall)
{
    // Count real objects after vanilla framing, excluding torches and stairs.
    int[] counts = new int[HarborCity.Storeys(id)];
    for (int x = hall.Left; x < hall.Right; x++)
    for (int y = hall.Top; y < hall.Bottom; y++)
    {
        Tile tile = Main.tile[x, y];
        if (!tile.HasTile || tile.TileType is TileID.Torches or TileID.Platforms ||
            TileObjectData.GetTileData(tile) is not { } data)
            continue;
        var origin = TileObjectData.TopLeft(x, y);
        Require(hall.Contains(new Rectangle(origin.X, origin.Y, data.Width, data.Height)) &&
            Main.tile[origin.X, origin.Y].TileType == tile.TileType && TileObjectData.IsTopLeft(origin.X, origin.Y),
            $"Orphan furniture in room {id} at {x},{y}");
        if (origin.X != x || origin.Y != y)
            continue;
        for (int i = x; i < x + data.Width; i++)
        for (int j = y; j < y + data.Height; j++)
            Require(Main.tile[i, j].TileType == tile.TileType && TileObjectData.TopLeft(i, j) == origin,
                $"Broken furniture in room {id} at {i},{j}");
        counts[(hall.Bottom - y - data.Height) / HarborCity.StoreyHeight]++;
    }
    for (int level = 0; level < counts.Length; level++)
        Require(counts[level] >= 2, $"Too little furniture in room {id}, level {level} ({counts[level]} objects)");
}

static void CheckFacade(int id)
{
    var house = HarborCity.Building(id);
    int flat = 0;
    for (int dx = -house.Radius; dx <= house.Radius; dx++)
    {
        int roof = HarborCity.Roof(id, dx);
        Require(roof >= house.Eave - house.Crown && roof <= house.Eave, $"Roof bounds {id}/{dx}");
        if (dx > -house.Radius && roof == HarborCity.Roof(id, dx - 1))
            flat++;
        for (int j = 0; j < id; j++)
        {
            int other = house.X + dx - HarborCity.Door(j).X;
            if (Math.Abs(other) <= HarborCity.Building(j).Radius)
                Require(roof > HarborCity.Door(j).Y || HarborCity.Roof(j, other) > HarborCity.Door(id).Y,
                    $"Facades {id} and {j} overlap");
        }
    }
    Require(flat > house.Radius && flat < house.Radius * 2, $"Terrace profile {id}");
    var art = new HarborFacade(id);
    Require(art.Width == (house.Radius * 2 + 1) * 8 && art.Height == (house.Crown + 4 + house.Front.Height) * 8 &&
        art.Pixels.Length == art.Width * art.Height && Array.Exists(art.Pixels, p => p.A == 0) &&
        Array.FindIndex(art.Pixels, (art.Height - house.Front.Height * 8) * art.Width, p => p.A != 255) < 0,
        $"Facade {id}");
    int top = 1 + Math.Max(HarborCity.Roof(id, 0), Math.Max(HarborCity.Roof(id, -1), HarborCity.Roof(id, 1)));
    Main.tile[house.X, top].WallType = WallID.None;
    Require(!HarborCity.Intact(id), $"Missing parapet undetected {id}");
    HarborCity.Repair(id);
    Require(HarborCity.Intact(id), $"Parapet repair {id}");
}

void CheckHouse(int id, Rectangle room)
{
    Rectangle hall = room;
    hall.Inflate(-5, -5);
    Point entry = HarborCity.Entry(id), resident = HarborCity.Resident(id);
    int storeys = HarborCity.Storeys(id);
    const int rise = HarborCity.StoreyHeight;
    // Clear bounds and threshold offsets from the last pre-expansion generator.
    ReadOnlySpan<(int Width, int Height, int Entry)> expected = [
        (36,23,20), (43,23,24), (51,47,29), (29,71,16), (46,23,26), (29,11,16), (44,35,25),
        (51,47,21), (51,23,21), (37,23,15), (41,23,17), (36,35,15), (51,35,21), (29,47,12)
    ];
    Require((hall.Width, hall.Height, entry.X - hall.Left) == expected[id] && hall.Height == storeys * rise - 1,
        $"Room dimensions {id}");
    Require(entry.Y == hall.Bottom && resident.Y == entry.Y &&
        Math.Abs(resident.X - entry.X) == 6, $"Entry and resident positions {id}");
    CheckCutaway(id, hall);
    CheckFurniture(id, hall);
    Rectangle visitor = new(entry.X * 16 - 2, entry.Y * 16 - 42, 20, 42);
    Require(HarborCity.VisibleInterior(id, visitor) == hall, $"Cutaway frame {id}");
    Main.tile[entry.X, entry.Y].ClearTile();
    Require(HarborCity.VisibleInterior(id, visitor) == room && HarborCity.Intact(id), $"Recess visibility {id}");
    Main.tile[entry.X, entry.Y].ResetToType(TileID.MarbleBlock);
    bool sky = false, sea = false;
    for (int x = room.Left; x < room.Right; x++)
    for (int y = room.Top; y < room.Bottom; y++)
    {
        Tile tile = Main.tile[x, y];
        if (!hall.Contains(x, y))
            Require(tile.HasTile && tile.TileType == TileID.MarbleBlock && tile.WallType == WallID.GraniteBlock,
                $"Interior detail outside hall {id}");
        else if (y >= entry.Y - 4 && (Math.Abs(x - entry.X) <= 3 || Math.Abs(x - resident.X) <= 1))
            Require(!tile.HasTile, $"Door or resident blocked {id}");
        if (tile.WallType == WallID.BlueStainedGlass && tile.IsWallFullbright)
        {
            sky |= tile.WallColor == PaintID.DeepSkyBluePaint;
            sea |= tile.WallColor == PaintID.DeepTealPaint;
        }
    }
    if (id is 1 or 4 or 7 or 13)
        Require(sky && sea, $"Sea view missing from tall window {id}");
    Vector2 feet = entry.ToWorldCoordinates(8, 0);
    Require(Walk(feet, Math.Sign(resident.X - entry.X), 32) ==
        resident.ToWorldCoordinates(8, 0), $"Walk to resident {id}");
    // Approach each flight from the previous landing so a gap across a gallery cannot go unnoticed.
    for (int floor = hall.Bottom; floor - rise > hall.Top; floor -= rise)
    {
        int x = hall.Left;
        while (x < hall.Right && Main.tile[x, floor - 1] is not
            { HasTile: true, TileType: TileID.Platforms, Slope: SlopeType.SlopeDownRight or SlopeType.SlopeDownLeft })
            x++;
        Require(x < hall.Right, $"First step {id}/{floor}");
        int dir = Main.tile[x, floor - 1].Slope == SlopeType.SlopeDownRight ? 1 : -1;
        int approach = (x - 2 * dir) * 16 + 8;
        feet = Walk(feet, Math.Sign(approach - feet.X), (int)Math.Abs(approach - feet.X) / 3);
        Require(Math.Abs(feet.X - approach) < 3 && feet.Y == floor * 16, $"Disconnected gallery {id}/{floor}");
        feet = Walk(feet, dir, 88);
        Require(feet.Y == (floor - rise) * 16, $"Indoor stair {id}/{floor}");
        CheckDrop(feet, id, ground: hall.Bottom);
    }
}

Point[] doors = [
    new(2962, 1044), new(3010, 1044), new(2976, 1008), new(3030, 972), new(3034, 1008),
    new(3089, 1044), new(3103, 936), new(3274, 972), new(3382, 1044), new(3319, 1008),
    new(3228, 1044), new(3363, 1008), new(3232, 1008), new(3271, 1044)
];
var b = MakePlayer(1);
var guard = new HarborRoomGuard();
Main.myPlayer = a.Player.whoAmI;
Main.BlackFadeIn = 0;
Vector2 stride = new(13.25f, 0), camera = new(603, 371), previous = new(606, 371);
void CheckCrossing(int room, Vector2 target)
{
    Require(a.Room == room && a.Player.position == target + stride && a.Player.velocity.X == 3f,
        $"Door position and velocity {room}");
    Require(a.Player.Bottom - Main.screenPosition == camera && a.Player.Bottom - Main.screenLastPosition == previous &&
        Main.BlackFadeIn == 0, $"Door camera {room}: current={a.Player.Bottom - Main.screenPosition}, previous={a.Player.Bottom - Main.screenLastPosition}, fade={Main.BlackFadeIn}");
}
for (byte i = 0; i < HarborMap.Count; i++)
{
    Rectangle room = HarborCity.Interior(i);
    Require(HarborCity.Door(i) == doors[i], $"Street address {i}");
    Require(room.Top >= 0 && room.Bottom <= 500 && HarborCity.RoomAt(room.Left, room.Top) == i &&
        HarborCity.RoomAt(room.Right - 1, room.Bottom - 1) == i, $"Room bounds {i}");
    for (int j = 0; j < i; j++)
        Require(!room.Intersects(HarborCity.Interior(j)), $"Rooms {i} and {j} overlap");
    WorldGen.RangeFrame(room.Left, room.Top, room.Right, room.Bottom);
    Require(HarborCity.Intact(i), $"House {i} damaged on generation");
    CheckFacade(i);
    CheckHouse(i, room);
    Require(a.FindFloor(HarborCity.Door(i), out Vector2 street), $"Street {i}");
    Require(a.FindFloor(HarborCity.Entry(i), out Vector2 entry), $"Door {i}");
    a.Player.position = street + stride;
    a.Player.velocity = new(3, 0);
    Main.screenPosition = a.Player.Bottom - camera;
    Main.screenLastPosition = a.Player.Bottom - previous;
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.Door, i);
    CheckCrossing(i, entry);
    b.Player.position = street - stride;
    b.Delay = 0;
    HarborSystem.Handle(b.Player, HarborAction.Door, i);
    Require(b.Room == i && b.Player.position == entry - stride, $"Shared room {i}");
    b.Delay = 0;
    HarborSystem.Handle(b.Player, HarborAction.LeaveRoom, i);
    Require(b.Room == -1 && b.Player.position == street - stride, $"Second visitor exit {i}");
    CheckCrossing(i, entry);
    byte other = (byte)((i + 1) % HarborMap.Count);
    b.Player.Bottom = HarborCity.Door(other).ToWorldCoordinates(8, 0);
    b.Delay = 0;
    HarborSystem.Handle(b.Player, HarborAction.Door, other);
    Require(b.Room == other && b.Room != a.Room, "Different rooms");
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.LeaveRoom, i);
    CheckCrossing(-1, street);
    Require(b.Room == other, "Independent return");
    b.Leave();
}
Console.WriteLine("PASS  Harbor spawn boundaries, street, terrace, beacon, pier, village and indoor platform drops");
void Act(HarborPlayer visitor, HarborAction action, byte argument = 0)
{
    visitor.Delay = 0;
    HarborSystem.Handle(visitor.Player, action, argument);
}
const byte inn = HarborStranger.Inn;
const int offered = 49;
for (int i = 0; i < 50; i++)
    a.Player.inventory[i] = new Item(ItemID.StoneBlock);
a.Player.inventory[offered] = new Item(HarborArcade.LeafType) { favorited = true };
a.Player.Bottom = HarborCity.Door(inn).ToWorldCoordinates(8, 0);
Act(a, HarborAction.Door, inn);
a.Player.Bottom = HarborStranger.Feet;
Act(a, HarborAction.TradeLeaf, inn);
Require(a.Player.HasItem(HarborArcade.LeafType), "No trade without the guest");
Main.npc[0] = new NPC { active = true, type = NPCID.SkeletonMerchant, Bottom = HarborStranger.Feet };
Act(a, HarborAction.TradeLeaf, inn);
Act(a, HarborAction.TradeLeaf, inn);
Require(a.Player.inventory[offered].type == HarborArcade.FlameType && a.Player.inventory[offered].favorited &&
    !a.Player.HasItem(HarborArcade.LeafType) && a.Player.inventory[0].type == ItemID.StoneBlock, "Full bag exchange");
HarborArcade.Exchange(a.Player, HarborAction.TradeFlame, 0);
Require(a.Player.inventory[0].type == ItemID.StoneBlock, "Stale trade confirmation preserves unrelated items");
Act(a, HarborAction.TradeFlame, inn);
Require(a.Player.inventory[offered].type == HarborArcade.LeafType && !a.Player.HasItem(HarborArcade.FlameType), "Return leaf");
Act(a, HarborAction.TradeLeaf, inn);
a.Leave();
Main.npc[0].active = false;
Point center = HarborArcade.Center;
Vector2 gate = HarborArcade.Door.ToWorldCoordinates(8, 0);
Vector2 portal = HarborArcade.Entry.ToWorldCoordinates(8, 0);
Require(SkyAiWorldSystem.TryGetSite(center.X, center.Y, out var kind, out _) && kind == SkyAiKind.Claude &&
    !SkyAiWorldSystem.TryGetCenter(kind, out _) && !guard.CanPlace(center.X, center.Y, TileID.Containers) &&
    !a.CanBeTeleportedTo(portal, "Test"), "Display cabinet isolation");
a.Player.Bottom = b.Player.Bottom = gate;
Act(b, HarborAction.Socket);
Act(b, HarborAction.EnterArcade);
Act(a, HarborAction.EnterArcade);
Require(!b.Lit && !b.InArcade && !a.InArcade, "No entering without a lit socket");
Act(a, HarborAction.Socket);
Require(a.Lit && !b.Lit && a.Player.Bottom == gate, "Door lights before entry");
a.Player.Bottom += new Vector2(128, 0);
a.Constrain();
Require(!a.Lit && a.Player.HasItem(HarborArcade.FlameType), "Walk away from the socket");
a.Player.Bottom = gate;
Act(a, HarborAction.Socket);
Act(a, HarborAction.EnterArcade);
a.Constrain();
Require(a.InArcade && !a.Lit && a.Room < 0 && a.Player.Bottom == portal &&
    a.Player.HasItem(HarborArcade.FlameType), "Arrive on Claude floor with the ruby");
b.Player.inventory[0] = new Item(HarborArcade.FlameType);
Act(b, HarborAction.Socket);
Act(b, HarborAction.EnterArcade);
Require(b.InArcade && b.Player.Bottom == portal, "Second guest");
b.Player.inventory[0].TurnToAir();
Act(b, HarborAction.LeaveArcade);
Require(a.InArcade && !b.InArcade && b.Player.Bottom == gate, "Return independently without a key");
a.Player.Center = center.ToWorldCoordinates();
Act(a, HarborAction.LeaveArcade);
Require(a.InArcade, "No remote exit");
a.Player.Bottom = portal;
Act(a, HarborAction.LeaveArcade);
Require(!a.InArcade && a.Player.Bottom == gate && a.Player.HasItem(HarborArcade.FlameType), "Return to beacon");
Act(a, HarborAction.Socket);
a.Player.inventory[offered].TurnToAir();
Act(a, HarborAction.EnterArcade);
a.Constrain();
Require(!a.InArcade && !a.Lit, "Flame must still be present at entry");
a.Player.inventory[offered] = new Item(HarborArcade.FlameType);
Act(a, HarborAction.Socket);
Act(a, HarborAction.EnterArcade);
Require(a.InArcade, "Second visit");
a.Player.dead = true;
a.Constrain();
a.Player.dead = false;
Require(!a.InArcade && !a.Lit && a.Player.HasItem(HarborArcade.FlameType), "Death clears only visit state");
a.Player.Bottom = portal;
a.Constrain();
Require(!a.InArcade && HarborSystem.Near(a.Player, HarborCity.Berth), "Unregistered arcade arrival");
Main.myPlayer = 254;
for (byte i = 0; i < HarborMap.Count; i++)
{
    Rectangle room = HarborCity.Interior(i);
    Require(a.FindFloor(HarborCity.Door(i), out Vector2 street), $"Return {i}");
    a.Player.position = street;
    a.Enter(i);
    Main.tile[room.Left, room.Top].ClearTile();
    Require(!HarborCity.Intact(i) && !guard.CanPlace(room.Left, room.Top, TileID.Containers), "Shell breach");
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.LeaveRoom, i);
    Require(a.Room == -1 && a.Player.position == street, $"Exit {i}");
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.Door, i);
    Require(a.Room == -1 && HarborSystem.Broken(i), "No re-entry");
    HarborCity.Repair(i);
    Require(HarborCity.Intact(i), "Repair");
}

// Late street coordinates from before the door click must not cause an immediate exit.
a.Player.position = HarborCity.Door(0).ToWorldCoordinates();
typeof(HarborPlayer).GetField("origin", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(a, a.Player.position);
typeof(HarborPlayer).GetField("transferTicks", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(a, 90);
var inside = HarborCity.Entry(0).ToWorldCoordinates(8, -42);
typeof(HarborPlayer).GetField("destination", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(a, inside);
a.Room = 0;
Main.netMode = NetmodeID.Server;
a.Constrain();
Require(a.Room == 0 && a.Player.position == inside, "Delayed pre-door position");
Main.netMode = NetmodeID.SinglePlayer;
a.OnRespawn();
a.Player.Bottom = HarborCity.Entry(2).ToWorldCoordinates(8, 0);
a.Constrain();
Require(a.Room == -1 && HarborSystem.Near(a.Player, HarborCity.Berth), "Hidden bed spawn");
a.ReleaseToStarSea();
a.Player.position = new Vector2(4500 * 16, 1000 * 16);
a.Constrain();
Require(!a.InHarbor && a.Player.position.X == 4500 * 16, "Other district");

static void CheckWorldState(int version, int wear)
{
    Require(HarborSystem.LegacyRooms == (version == 1) && HarborSystem.Terraced == (version >= 3) &&
        HarborSystem.ExpandedRooms == (version == 3) &&
        HarborSystem.Built && HarborSystem.Core && HarborSystem.Broken(10) &&
        HarborSystem.Sail == 2 && HarborSystem.Hull == 2 && HarborSystem.Wear == wear, $"World state v{version}");
    Require(HarborSystem.HasArcade == (version == 6), $"Arcade availability v{version}");
    bool quay = version >= 5;
    Require(HarborSpawn.InCity(HarborCity.Interior(0).Location) &&
        HarborSpawn.InCity(HarborCity.Berth) && HarborSpawn.InCity(new(HarborMap.PierEnd, HarborMap.Ground)) == quay &&
        HarborSpawn.InCity(HarborArcade.Entry) == (version == 6), $"Safe areas v{version}");
    Require(HarborSystem.CompactQuay == quay && HarborCity.Flights.Length == (quay ? 8 : 13) &&
        HarborCity.Galleries[0].Left == (quay ? 2946 : 2895) &&
        HarborCity.Door(0).X == (quay ? 2962 : 2842) && HarborCity.Door(8).X == (quay ? 3382 : 3420) &&
        HarborCity.Berth.X == (quay ? 3693 : 3562) &&
        HarborMap.Surface(3584) == (quay ? 1065 : 1044), $"Quay coordinates v{version}");
    // Fixed addresses on both sides of the quay, one in each hidden row.
    if (version == 1)
        Require(HarborCity.Interior(0) == new Rectangle(2291, 136, 79, 44) && HarborCity.Entry(0) == new Point(2303, 175) &&
            HarborCity.Interior(7) == new Rectangle(2273, 349, 115, 61) && HarborCity.Entry(7) == new Point(2285, 405) &&
            HarborCity.Roof(0, 0) == 1012 && HarborCity.Roof(7, 9) == 904, "Original rooms and roofs");
    if (version is 2 or 4 or 5 or 6)
        Require(HarborCity.Interior(0) == new Rectangle(2307, 147, 46, 33) && HarborCity.Entry(0) == new Point(2332, 175) &&
            HarborCity.Interior(7) == new Rectangle(2300, 353, 61, 57) && HarborCity.Entry(7) == new Point(2326, 405),
            $"Compact rooms v{version}");
    if (version == 2)
        Require(HarborCity.Roof(0, 0) == 1018 && HarborCity.Roof(7, 9) == 915, "Gabled roofs");
    if (version == 3)
        Require(HarborCity.Interior(0) == new Rectangle(2293, 142, 75, 38) && HarborCity.Entry(0) == new Point(2330, 175) &&
            HarborCity.Interior(7) == new Rectangle(2278, 344, 105, 66) && HarborCity.Entry(7) == new Point(2330, 405),
            "Expanded room save compatibility");
    if (version >= 2)
        for (int id = 0; id < HarborMap.Count; id++)
        {
            Rectangle hall = HarborCity.Interior(id);
            hall.Inflate(-5, -5);
            CheckCutaway(id, hall);
        }
}

void CheckWorldData(int version, int wear)
{
    using var bytes = new MemoryStream();
    using var writer = new BinaryWriter(bytes);
    system.NetSend(writer);
    Require(bytes.GetBuffer()[bytes.Length - 1] == (version == 2 ? 0 : version), $"WorldData layout byte v{version}");
    bytes.Position = 0;
    system.ClearWorld();
    system.NetReceive(new BinaryReader(bytes));
    Require(bytes.Position == bytes.Length, $"Unread WorldData v{version}");
    CheckWorldState(version, wear);
}
for (int version = 1; version <= 6; version++)
{
    system.ClearWorld();
    system.LoadWorldData(new TagCompound
    {
        // This mast fixture reuses the v6 street. Exercise the actual old streets separately.
        ["HarborInsetWalls"] = true,
        ["HarborVersion"] = version, ["Closed"] = 1024, ["Built"] = true, ["Core"] = true,
        ["Sail"] = (byte)2, ["Hull"] = (byte)2, ["Wear"] = (byte)1
    });
    Tile mast = Main.tile[3156, 774];
    ushort gilt = mast.WallType;
    mast.WallType = WallID.GoldBrick;
    HarborSystem.RefreshFinishes();
    var saved = new TagCompound();
    system.SaveWorldData(saved);
    Require(mast.WallType == gilt && gilt != WallID.GoldBrick && saved.GetBool("HarborFinishes"),
        $"Beacon mast refresh v{version}");
    Require(saved.GetInt("HarborVersion") == version, $"Saved layout v{version}");
    system.ClearWorld();
    system.LoadWorldData(saved);
    Require(!HarborShip.CanSail(0, 3) && ShipModRegistry.Key(ShipSlot.Hull) == "", "Legacy chart and slots");
    CheckWorldState(version, 1);
    CheckWorldData(version, 1);
}
// Walk from Bruno to the blue star, including the stone-to-platform seam.
Vector2 startFeet = HarborCity.Door(8).ToWorldCoordinates(8, 0);
Vector2 berth = HarborCity.Berth.ToWorldCoordinates(8, 0);
Vector2 arrival = Walk(startFeet, 1, (int)(berth.X - startFeet.X) / 3);
Require(Vector2.Distance(arrival, berth) < 3, $"Walk to pier head {arrival}");
a.Player.Bottom = arrival;
b.Shore(0);
HarborShip.Handle(a, HarborAction.Board, 0);
HarborShip.Handle(b, HarborAction.Board, 0);
Require(a.Sailing && b.Sailing && HarborShip.Pilot == 0, "Board together at the pier");
HarborShip.Handle(b, HarborAction.Land, 0);
HarborShip.Handle(a, HarborAction.Land, 0);
Require(!a.Sailing && !b.Sailing && a.Player.Bottom == berth && b.Player.Bottom == berth, "Disembark at the pier");
foreach (byte dst in new byte[] { 1, 2, 0 })
{
    var (west, east) = HarborMap.Limits(a.Region);
    foreach (int x in new[] { west + 79, east - 79 })
    {
        a.Player.Center = new Vector2(x * 16, (HarborMap.Surface(x) - 3) * 16);
        float y = a.Player.Center.Y;
        a.Constrain();
        Require(Math.Abs(a.Player.Center.X - x * 16) == HarborMap.Loop * 16 && a.Player.Center.Y == y &&
            HarborMap.Surface(x) == HarborMap.Surface((int)a.Player.Center.X / 16) && !a.Sailing, "Current");
    }
    a.Shore(a.Region);
    HarborShip.Handle(a, HarborAction.Board, 0);
    HarborShip.Handle(b, HarborAction.Board, 0);
    Require(a.Sailing && b.Sailing && HarborShip.Pilot == 0, "Board");
    PassageTests.Sail(a, b, dst);
    Require(a.Region == dst && b.Region == dst && !a.Sailing && !b.Sailing, "Arrival");
}

CheckWorldData(6, 3);
Main.netMode = NetmodeID.MultiplayerClient;
static void Visit(params byte[] payload) =>
    HarborPackets.Handle(new BinaryReader(new MemoryStream(payload)), 0, PacketType.HarborVisit, payload.Length + 1);
static void DoorVisit(byte encodedRoom, Vector2 feet, byte flags = 6, byte region = 0) =>
    Visit([0, encodedRoom, region, flags, .. BitConverter.GetBytes(feet.X), .. BitConverter.GetBytes(feet.Y)]);
Visit(0, 0, 0, 10);
Require(a.InArcade && !a.InNeonArcade && !a.Lit, "Claude join snapshot");
Visit(0, 0, 0, 18);
Require(a.Lit && !a.InArcade, "Socket sync");
DoorVisit(0, portal, 14);
Require(!a.Lit && a.InArcade && a.Player.Bottom == portal, "Arcade transfer");
Visit(0, 1, 0, 10);
Visit(0, 0, 1, 10);
Visit(0, 0, 0, 26);
Require(a.InArcade && a.Room < 0 && a.Region == 0, "Reject mixed arcade flags");
DoorVisit(0, gate);
Require(!a.InArcade && a.Player.Bottom == gate, "Arcade exit sync");
Visit(0, 6, 0, 2);
Require(a.Room == 5, "Visit reply");
Visit(0, 12, 2, 3);
Visit(0, 12, 0);
Visit(0, 12, 0, 255);
Visit(0, 15, 0, 2);
Require(a.Room == 5, "Malformed visit");
Vector2 outsideFeet = HarborCity.Door(5).ToWorldCoordinates(8, 0) + stride;
Vector2 insideFeet = HarborCity.Entry(5).ToWorldCoordinates(8, 0) + stride;
a.Player.Bottom = insideFeet;
DoorVisit(2, HarborCity.Entry(1).ToWorldCoordinates(8, 0));
DoorVisit(0, HarborCity.Door(4).ToWorldCoordinates(8, 0));
Require(a.Room == 5 && a.Player.Bottom == insideFeet, "Reject direct room change or wrong street exit");
DoorVisit(0, outsideFeet);
Require(a.Room == -1 && a.Player.Bottom == outsideFeet, "Door exit reply");
DoorVisit(6, insideFeet, flags: 2);
DoorVisit(6, insideFeet, flags: 7);
DoorVisit(6, insideFeet, region: 1);
DoorVisit(6, new(float.NaN, insideFeet.Y));
DoorVisit(6, insideFeet + Vector2.UnitY);
DoorVisit(6, insideFeet + Vector2.UnitX * 112);
Require(a.Room == -1 && a.Player.Bottom == outsideFeet && !a.Sailing, "Reject malformed door replies");
DoorVisit(6, insideFeet);
Require(a.Room == 5 && a.Player.Bottom == insideFeet, "Door entry reply");
a.Player.Bottom = outsideFeet;
a.Constrain();
Require(a.Room == 5 && a.Player.Bottom == insideFeet, "Delayed street coordinates after door reply");
// Worlds without a generated grove still expose only their original three routes.
Main.netMode = NetmodeID.SinglePlayer;
Require(HarborMap.Regions == 3 && HarborRooms.Count == 14, "No landfall in earlier saves");
Main.maxTilesX = 7200;
system.LoadWorldData(generated);
Require(HarborSystem.WideShore && Grove.ShoreLeft == 4216 && Grove.ShoreRight == 4894 &&
    Grove.Pools.Length == 6 && Grove.Current == 32 && Grove.Pier.X == 4908, "Earlier 7200-wide expansion");
var legacyGrove = new TagCompound { ["HarborVersion"] = 6, ["ShamanGrove"] = true, ["Built"] = true, ["Core"] = true,
    ["Closed"] = 0x3fff, ["ShamanGroveLeafPlaced"] = true };
system.LoadWorldData(legacyGrove);
using (var bytes = new MemoryStream())
{
    system.NetSend(new BinaryWriter(bytes));
    system.LoadWorldData(generated);
    bytes.Position = 0;
    system.NetReceive(new BinaryReader(bytes));
    Require(bytes.Position == bytes.Length && bytes.Length == 23 && bytes.ToArray()[^1] == 0xc6 && HarborSystem.LeafPlaced &&
        HarborMap.Limits(3) == (4050, 5060) && Grove.Center == 4555 && !HarborSystem.WideShore &&
        Grove.ShoreLeft == 4280 && Grove.ShoreRight == 4816 && Grove.Current == 96 && Grove.Pools.Length == 4 &&
        Grove.Pier.X == 4830 && HarborShip.Mooring(3) == 4856 * 16 && HarborShip.Marker(3) == 4932 * 16 &&
        HarborSystem.Broken(13) && Grove.Surface(4240) > HarborMap.Sea, "Old grove save and WorldData");
    var roundTrip = new TagCompound();
    system.SaveWorldData(roundTrip);
    Require(!roundTrip.ContainsKey("ShamanGroveVersion") && roundTrip.GetInt("Closed") == 0x3fff,
        "No layout migration or room flag changes");
    GrovePreview.CheckStreet();
    GrovePreview.CheckSurround();
    GrovePropTests.Regenerate();
    GrovePropTests.Run();
    Require(Grove.Pier.X == 4830 && Main.tile[4830, HarborMap.Ground].TileType == TileID.WoodBlock &&
        !Main.tile[4908, HarborMap.Ground].HasTile, "Narrow pier and coastline");
}
a.Shore(0);
b.Shore(0);
Voyage(3);
GroveTests.Legacy(a);
HarborShip.Handle(b, HarborAction.Ferry, 0);
Require(b.Region == 0 && a.Region == 3 && HarborShip.Region == 3, "Old ferry");
a.Shore(3);
b.Shore(3);
Voyage(0);
Main.maxTilesX = starSea.Width;
generated["Built"] = generated["Core"] = true;
system.ClearWorld();
system.LoadWorldData(generated);
using (var bytes = new MemoryStream())
{
    system.NetSend(new BinaryWriter(bytes));
    system.ClearWorld();
    bytes.Position = 0;
    system.NetReceive(new BinaryReader(bytes));
    Require(bytes.Position == bytes.Length && bytes.Length == 23 && bytes.ToArray()[^1] == 0x86 && HarborSystem.HasArcade &&
        HarborMap.Regions == 5 && HarborRooms.Count == 28 && HarborSystem.HasSteel &&
        HarborMap.Limits(3) == (6200, 8000) && Grove.Center == 7100 && HarborSystem.WideShore, "New grove save and WorldData");
}
Require(generated.GetInt("ShamanGroveVersion") == 1 && Grove.ShoreLeft == 6510 &&
    Grove.ShoreRight == 7690 && Grove.Current == 96 && Grove.Pools.Length == 10 && Grove.Pier.X == 7704 &&
    HarborShip.Mooring(3) == 7730 * 16 && HarborShip.Marker(3) == 7872 * 16 &&
    Grove.ShoreLeft - Grove.West == 310 && Grove.East - Grove.ShoreRight == 310 &&
    Grove.VillageEdge(-1) == 6950 * 16 && Grove.VillageEdge(1) == 7251 * 16, "Deep forest and dock");
GrovePreview.CheckStreet();
GrovePropTests.Regenerate();
GrovePropTests.Run();
Require(Main.tile[Grove.Fire.X, Grove.Fire.Y - 1].TileType == ModContent.TileType<GroveHearthTile>(), "Village hearth");
Require(!Main.tile[Grove.West - 1, HarborMap.Floor - 1].HasTile &&
    !Main.tile[Grove.East, HarborMap.Floor - 1].HasTile && Grove.Sanctuary(Grove.Fire) &&
    Grove.Mist(Grove.Fire.X) == 1 && Grove.Mist(HarborShip.Marker(3) / 16) == 0, "Grove edges and atmosphere");
NeonTests.VerifyMap();
for (int x = Grove.West; x < Grove.East; x++)
{
    int ground = Grove.Surface(x);
    Require(WorldGen.SolidTile(x, ground) && Main.tile[x, HarborMap.Floor - 1].HasTile, $"Grove floor {x}");
    Require(HarborMap.InRegion(new Vector2(x * 16, 1000 * 16)) &&
        StarTide.Submerged(new Vector2(x * 16, 1051 * 16)) == (!Grove.Forest(x) && ground > 1051), $"Tide {x}");
    if (Grove.Village(x))
        Require(ground == HarborMap.Ground &&
            !Collision.SolidCollision(new Vector2(x * 16, ground * 16 - 42), 16, 42), $"Village street {x}");
}
foreach (var (left, right, depth) in Grove.Pools)
{
    int x = (left + right) / 2;
    Require(Main.tile[x, Grove.Water].LiquidAmount == 255 && Main.tile[x, Grove.Water + depth].HasTile &&
        !StarTide.Submerged(new Vector2(x * 16, (Grove.Water + 4) * 16)) &&
        !Grove.Sanctuary(new(x, Grove.Water)), $"Swamp pool {x}");
}
foreach (int direction in new[] { -1, 1 })
{
    int start = Grove.Center - direction * (Grove.Stair + 3);
    Vector2 feet = new(start * 16 + 8, HarborMap.Ground * 16);
    feet = Walk(feet, direction, 260);
    CheckDrop(Walk(new(start * 16 + 8, HarborMap.Ground * 16), direction, 80), region: Grove.Region);
    Require(feet.Y == Grove.Deck * 16, $"Climb {direction}, {feet}");
    feet = Walk(feet, direction, 1010);
    Require(feet.Y == Grove.Deck * 16 && (feet.X / 16 - Grove.Center) * direction > 90, $"Bridge {direction}, {feet}");
    feet = Walk(feet, direction, 290);
    Require(feet.Y == HarborMap.Ground * 16 && (feet.X / 16 - Grove.Center) * direction > Grove.Stair,
        $"Descend {direction}, {feet}");
    Vector2 lower = Walk(new((Grove.Center - direction * 134) * 16 + 8, HarborMap.Ground * 16), direction, 1420);
    Require(lower.Y == HarborMap.Ground * 16 && (lower.X / 16 - Grove.Center) * direction > 130, $"Lower street {direction}");
}

void Voyage(byte target)
{
    HarborShip.Handle(a, HarborAction.Board, 0);
    HarborShip.Handle(b, HarborAction.Board, 0);
    Require(a.Sailing && b.Sailing && HarborShip.Pilot == 0, "Grove boarding");
    PassageTests.Sail(a, b, target);
    Require(HarborShip.Docked && HarborShip.Region == target && a.Region == target && b.Region == target &&
        !a.Sailing && !b.Sailing && HarborSystem.Near(a.Player, HarborMap.Landing(target)) &&
        HarborSystem.Near(b.Player, HarborMap.Landing(target)), "Grove shared voyage");
}
a.Shore(0);
b.Shore(0);
Voyage(3);
var groveGuard = new GroveGuard();
Require(!groveGuard.CanPlace(Grove.Pier.X, Grove.Pier.Y - 1, TileID.WoodBlock), "Unobstructed pier");
static void ShipReply(byte region, byte frame)
{
    byte[] packet = [region, HarborShip.Nobody, 0, 0, 0, 0, region, region, 0, frame];
    HarborPackets.Handle(new BinaryReader(new MemoryStream(packet)), 0, PacketType.HarborShip, 11);
}
Main.netMode = NetmodeID.MultiplayerClient;
HarborShip.Reset();
ShipReply(3, 0);
ShipReply(0, 1);
ShipReply(5, 0);
Require(HarborShip.Region == 3 && HarborShip.Docked, "Ship reply range and region");
Visit(0, 1, 3, 2);
Visit(0, 15, 3, 3);
Visit(0, 21, 3, 2);
Visit(0, 15, 4, 2);
Require(a.Room == -1 && a.Region == 3, "Reject unknown, sailing and cross-region rooms");
Main.netMode = NetmodeID.SinglePlayer;
Main.myPlayer = 0;
Require(StarTideBackdrop.Period == Grove.Current * 16 &&
    HarborAurora.Light(6280 * 16, 1) == HarborAurora.Light((6280 + Grove.Current) * 16, 1), "Grove sky period");
Require(HarborShip.Mooring(3) > Grove.Pier.X * 16 && HarborShip.Marker(3) > HarborShip.Mooring(3) &&
    StarTide.Submerged(new(HarborShip.Mooring(3), HarborShip.Waterline)), "East mooring");
HarborShip.Handle(a, HarborAction.Board, 0);
HarborShip.Handle(a, HarborAction.Land, 0);
Require(!a.Sailing && HarborSystem.Near(a.Player, Grove.Pier), "Disembark");
foreach (int x in new[] { Grove.West + 79, Grove.East - 79 })
{
    a.Player.Center = new(x * 16, 1052 * 16);
    a.Constrain();
    Require(Math.Abs(a.Player.Center.X - x * 16) == Grove.Current * 16 && a.Player.Center.Y == 1052 * 16 &&
        Grove.Surface(x) == Grove.Surface((int)a.Player.Center.X / 16), "Grove current");
}
a.Player.Bottom = Grove.Fire.ToWorldCoordinates(8, 0);
HarborShip.Handle(a, HarborAction.Board, 0);
HarborShip.Handle(a, HarborAction.Ferry, 0);
Require(a.Region == 3 && !a.Sailing, "Reject boat away from pier");
// Previous long teleports set the vanilla fade. This fixture has no render ticks to clear it.
Main.BlackFadeIn = 0;
for (byte id = HarborMap.Count; id <= Grove.Secret; id++)
{
    Rectangle outer = Grove.Interior(id);
    WorldGen.RangeFrame(outer.Left, outer.Top, outer.Right, outer.Bottom);
    Require(outer.Top >= 0 && outer.Bottom < 500 && outer.Left >= 4300 && outer.Right <= 5600 &&
        HarborRooms.RoomAt(outer.Left, outer.Top) == id && HarborRooms.RoomAt(outer.Right - 1, outer.Bottom - 1) == id,
        $"Tree house bounds {id}");
    for (int other = 0; other < id; other++)
        Require(!outer.Intersects(HarborRooms.Interior(other)), "Tree house overlap");
    Point entry = Grove.Entry(id), door = Grove.Door(id);
    bool damaged = false;
    Require(!groveGuard.CanKillTile(entry.X, entry.Y, TileID.LivingWood, ref damaged) &&
        !groveGuard.CanPlace(door.X, door.Y - 2, TileID.WoodBlock) && !groveGuard.Slope(door.X, door.Y, TileID.Platforms) &&
        Grove.Sanctuary(entry), $"Grove shell and landing protections {id}");
    int furniture = 0;
    for (int x = outer.Left; x < outer.Right; x++)
    for (int y = outer.Top; y < outer.Bottom; y++)
    {
        Tile t = Main.tile[x, y];
        if (t.HasTile && t.TileType != TileID.Torches && TileObjectData.GetTileData(t) != null && TileObjectData.IsTopLeft(x, y))
            furniture++;
    }
    Require(furniture >= 2 && !guard.CanPlace(entry.X, entry.Y - 2, TileID.WoodBlock), $"Interior furniture and guard {id}");
    Require(a.FindFloor(door, out Vector2 street), $"Tree door {id}");
    Require(a.FindFloor(entry, out Vector2 insideSpot), $"Tree house {id}");
    a.Player.position = street + stride;
    a.Player.velocity = new(3, 0);
    Main.screenPosition = a.Player.Bottom - camera;
    Main.screenLastPosition = a.Player.Bottom - previous;
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.Door, id);
    CheckCrossing(id, insideSpot);
    Rectangle netRoom = outer;
    netRoom.Inflate(-5, -5);
    Require(HarborCity.VisibleInterior(id, a.Player.Hitbox) == netRoom, $"Grove cutaway {id}");
    if (Grove.Treehouse(id))
    {
        var house = Grove.Building(id);
        Require(netRoom.Width == house.Span && netRoom.Height == house.Ridge &&
            netRoom.Center.X == entry.X && netRoom.Bottom == entry.Y, $"Grove doorway alignment {id}");
        for (int x = netRoom.Left; x < netRoom.Right; x++)
        {
            int h = house.Ceiling(x - entry.X), roof = entry.Y - h - 1;
            Require(WorldGen.SolidTile(x, roof) && !WorldGen.SolidTile(x, roof + 1) &&
                !groveGuard.CanKillTile(x, roof, TileID.LivingWood, ref damaged) &&
                Main.tile[door.X + x - entry.X, door.Y - h].WallType == ModContent.WallType<GroveMossWall>(),
                $"Grove profile {id}, column {x}");
        }
    }
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.Service, id);
    Require(a.Room == id && !HarborSystem.Broken(id), "No ship services or damage flags in a tree house");
    byte otherId = id == Grove.Secret ? (byte)14 : (byte)(id + 1);
    b.Player.Bottom = Grove.Door(otherId).ToWorldCoordinates(8, 0);
    b.Delay = 0;
    HarborSystem.Handle(b.Player, HarborAction.Door, otherId);
    Require(b.Room == otherId && HarborRooms.Interior(b.Room).Contains(b.Player.Center.ToTileCoordinates()) &&
        !a.CanBeTeleportedTo(b.Player.position, "test"), "Grove room isolation");
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.LeaveRoom, id);
    CheckCrossing(-1, street);
    Require(b.Room == otherId && b.Region == 3, "Grove separate exits");
    b.Leave();
    Main.netMode = NetmodeID.MultiplayerClient;
    Vector2 target = entry.ToWorldCoordinates(8, 0);
    DoorVisit((byte)(id + 1), target, region: 0);
    Require(a.Room == -1, "Reject grove room in harbour");
    DoorVisit((byte)(id + 1), target, region: 3);
    Visit(1, (byte)(otherId + 1), 3, 2);
    Require(a.Room == id && a.Player.Bottom == target && b.Room == otherId, $"Grove door packets {id}");
    DoorVisit(0, door.ToWorldCoordinates(8, 0), region: 3);
    Require(a.Room == -1 && b.Room == otherId && a.Region == 3, "Grove exit packet");
    Visit(1, 0, 3, 2);
    Main.netMode = NetmodeID.SinglePlayer;
}
GrovePreview.CheckSurround();
a.Player.Bottom = Grove.Door(Grove.Secret).ToWorldCoordinates(8 + 4 * 16, 0);
a.Delay = 0;
HarborSystem.Handle(a.Player, HarborAction.Door, Grove.Secret);
Require(a.Room == -1, "Secret door discovery range");
a.Player.Bottom = Grove.Door(14).ToWorldCoordinates(8, 0);
a.Enter(14);
for (int dx = -7; dx <= 7; dx++)
    Main.tile[Grove.Door(14).X + dx, HarborMap.Ground].ClearTile();
a.Leave();
Require(a.Room == -1 && a.Region == 3 && HarborSystem.Near(a.Player, Grove.Pier), "Obstructed return to grove pier");
Main.netMode = NetmodeID.MultiplayerClient;
Grove.Generate();
Require(!Main.tile[Grove.Door(14).X, HarborMap.Ground].HasTile, "Client must not regenerate the village");
Main.netMode = NetmodeID.SinglePlayer;
Require(WorldGen.SolidTile(Grove.Altar.X, Grove.Altar.Y) &&
    !Main.tile[Grove.Altar.X, Grove.Altar.Y - 1].HasTile, "Empty leaf altar");
a.Shore(3);
b.Shore(3);
HarborShip.Handle(b, HarborAction.Ferry, 0);
Require(b.Region == 0 && a.Region == 3 && HarborShip.Region == 3, "Solo ferry");
b.Shore(3);
Voyage(0);
Console.WriteLine("PASS  Grove shores, marshes, tide boundary, both stairs and bridge, six interiors, door packets, two players, ship and ferry");

SteelTests.Run(system, generated, a, b, Walk, Voyage);
PassageTests.Handover(a, b);
GroveTests.Run(a, b);
SteelTests.Packets();
PacketTests.Run();
PassageTests.ShipyardOrders(system, a, b);
PassageTests.Landings(system, generated, a, travel);
HarborCity.CheckStreetWalls(system, starSea, a);
system.ClearWorld();
system.LoadWorldData(generated);
NeonTests.Run(a, b, starSea);

foreach (string lang in new[] { "zh-Hans", "en-US" })
    foreach (string module in new[] { "Harbor", "HarborResidents", "ShamanGrove", "SteelShudder", "Items", "Subworlds" })
    {
        var root = Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.{module}.hjson");
        if (module == "SteelShudder")
            for (int id = 20; id <= 27; id++)
                Require(!string.IsNullOrWhiteSpace(root["Room" + id]), $"Missing {lang} city room {id}");
        if (module == "Harbor")
            foreach (string key in new[] { "Socket", "EnterArcade", "LeaveArcade", "TradeLeaf", "TradeFlame",
                "LeafSlot", "PlaceLeaf", "EnterNeon", "LeaveNeon", "Route4", "PortInfo4", "SteelLaw" })
                Require(!string.IsNullOrWhiteSpace(root[key]), $"Missing {lang} Harbor.{key}");
    }
Console.WriteLine("PASS  Star Sea bounds, world load, night scan, saved layers, sky and prism, return gate and cooldown, localization, street and indoor stairs, star tide, 14 terraces, furnished rooms and cutaways, door camera and packets, six save and WorldData layouts, tavern trades, Claude arcade, pier surfacing, crossing and boarding, two travellers, currents and five ports");

sealed class Travel : IHarborTravel, IFirmamentTravel
{
    public int Entries, Exits, Slot;
    public bool Active => Entries > Exits;
    public bool InMainWorld => !Active;
    public bool InFirmament => false;
    public void Enter(int player)
    {
        Slot = player;
        Entries++;
    }
    public void Exit() => Exits++;
    void IFirmamentTravel.Exit() => throw new InvalidOperationException("Wrong return route");
}
