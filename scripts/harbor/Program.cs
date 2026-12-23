// Exercise the production generators, movement and voyage code without a graphics device.
// This is an offline SDK test. No local worlds, sockets, workshop or live server are used.
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.Tools;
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
foreach (Type loader in new[] { typeof(TileLoader), typeof(WallLoader) })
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
var prism = new FirmamentDebugPrism();
typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(prism, new Item { type = ItemID.Count });
ContentInstance.Register(prism);
HarborFixtures.Register();

static HarborPlayer MakePlayer(int slot)
{
    var player = new Player { active = true, whoAmI = slot };
    Main.player[slot] = player;
    var visit = new HarborPlayer();
    ModPlayer[] mods = [visit, new FirmamentTraveler()];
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
foreach (GenPass pass in starSea.Tasks)
    pass.Apply(new GenerationProgress(), null);
WorldGen.gen = false;
WorldGen.Hooks.Initialize();
WorldGen.Hooks.WorldLoaded();
WorldGen.mysticLogsEvent.StartNight();
Require((Main.maxTilesX, Main.maxTilesY) == (7200, 1950) && Main.worldSurface == 1180 &&
    Main.rockLayer == 1462 && Main.rockLayer < Main.UnderworldLayer, "Star Sea dimensions and layers");
var generated = new TagCompound();
system.SaveWorldData(generated);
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
if (args is ["--map", var destination])
{
    HarborPreview.Export(destination);
    return;
}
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
ShatteredFirmamentSystem.UsePrism(a.Player, true);
Require(travel.Entries == 2, "Prism delay");
travel.Enter(0);
Require(!StarTide.Submerged(new Vector2(6800 * 16, 1060 * 16)) && !Main.tile[6800, 1100].HasTile,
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

Require(HarborCity.Flights.Length == 8, "Compact street stairs");
foreach (var (start, floor, dir) in HarborCity.Flights)
    Require(Walk(new(start * 16 + 8 - 40 * dir, floor * 16), dir, 224).Y <= (floor - 36) * 16,
        $"Stair at {start}");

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
    Main.tile[house.X, HarborCity.Roof(id, 0)].WallType = WallID.None;
    Require(!HarborCity.Intact(id), $"Missing parapet undetected {id}");
    HarborCity.Repair(id);
    Require(HarborCity.Intact(id), $"Parapet repair {id}");
}

static void CheckHouse(int id, Rectangle room)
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
        Main.BlackFadeIn == 0, $"Door camera {room}");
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
a.Player.position = new Vector2(7000 * 16, 1000 * 16);
a.Constrain();
Require(!a.InHarbor && a.Player.position.X == 7000 * 16, "Other district");

static void CheckWorldState(int version, int wear)
{
    Require(HarborSystem.LegacyRooms == (version == 1) && HarborSystem.Terraced == (version >= 3) &&
        HarborSystem.ExpandedRooms == (version == 3) &&
        HarborSystem.Built && HarborSystem.Core && HarborSystem.Broken(10) &&
        HarborSystem.Sail == 2 && HarborSystem.Hull == 2 && HarborSystem.Wear == wear, $"World state v{version}");
    Require(HarborSystem.HasArcade == (version == 6), $"Arcade availability v{version}");
    bool quay = version >= 5;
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
        ["HarborVersion"] = version, ["Closed"] = 1024, ["Built"] = true, ["Core"] = true,
        ["Sail"] = (byte)2, ["Hull"] = (byte)2, ["Wear"] = (byte)1
    });
    var saved = new TagCompound();
    system.SaveWorldData(saved);
    Require(saved.GetInt("HarborVersion") == version, $"Saved layout v{version}");
    system.ClearWorld();
    system.LoadWorldData(saved);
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
    HarborShip.Handle(b, HarborAction.Sail, 0);
    Require(HarborShip.Heading == 0, "Passenger control");
    HarborShip.Handle(a, HarborAction.Sail, 0);
    for (int tick = 0; tick < 1400; tick++)
    {
        HarborShip.Update();
        a.Constrain();
        b.Constrain();
    }
    Require(HarborShip.AtMarker, "Buoy");
    HarborShip.Handle(a, HarborAction.Course, 14);
    Require(a.Sailing, "Invalid course");
    HarborShip.Handle(a, HarborAction.Course, dst);
    Require(a.Region == dst && b.Region == dst && !a.Sailing && !b.Sailing, "Arrival");
}

CheckWorldData(6, 3);
Main.netMode = NetmodeID.MultiplayerClient;
static void Visit(params byte[] payload) =>
    HarborPackets.Handle(new BinaryReader(new MemoryStream(payload)), 0, PacketType.HarborVisit, payload.Length + 1);
static void DoorVisit(byte encodedRoom, Vector2 feet, byte flags = 6, byte region = 0) =>
    Visit([0, encodedRoom, region, flags, .. BitConverter.GetBytes(feet.X), .. BitConverter.GetBytes(feet.Y)]);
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
foreach (string lang in new[] { "zh-Hans", "en-US" })
    foreach (string module in new[] { "Harbor", "HarborResidents", "ShamanGrove", "Items", "Subworlds" })
        Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.{module}.hjson");
Console.WriteLine("PASS  Star Sea bounds, world load, night scan, saved layers, sky and prism, return gate and cooldown, localization, street and indoor stairs, star tide, 14 terraces, furnished rooms and cutaways, door camera and packets, six save and WorldData layouts, tavern trades, Claude arcade, pier surfacing, crossing and boarding, two travellers, currents and three routes");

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
