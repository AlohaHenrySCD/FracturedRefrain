// Exercise the production generators, movement and voyage code without a graphics device.
// This is an offline SDK test. No local worlds, sockets, workshop or live server are used.
using System;
using System.IO;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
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
Require(generated.GetInt("HarborVersion") == 2 && !HarborSystem.LegacyRooms && HarborMap.Count == 14,
    "New room layout");
var layers = (Main.worldSurface, Main.rockLayer);
Main.worldSurface = 2650;
Main.rockLayer = 2750;
starSea.PostReadFile();
Require((Main.worldSurface, Main.rockLayer) == layers, "Invalid saved Star Sea layers");
WorldGen.Hooks.WorldLoaded();
WorldGen.mysticLogsEvent.StartNight();
WorldGen.RangeFrame(HarborMap.Left - 1, 700, HarborMap.Right + 1, HarborMap.Ground + 1);
Require(StarTide.Submerged(new Vector2(Main.spawnTileX * 16, (Main.spawnTileY - 1) * 16)), "Stranding");
Require((Main.spawnTileX, Main.spawnTileY) == (2756, 1052) && HarborCity.Berth == new Point(3562, 1044),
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

foreach ((int start, int floor, int dir) in new (int, int, int)[]
{
    (2920,1044,1), (3088,1044,1), (3208,1044,1), (3274,1044,1),
    (3025,1044,-1), (3192,1044,-1), (3461,1044,-1), (2966,1008,1),
    (3049,1008,1), (3132,1008,1), (3349,1008,-1), (3047,972,1), (3308,972,-1)
})
    Require(Walk(new(start * 16 + 8 - 40 * dir, floor * 16), dir, 224).Y <= (floor - 36) * 16,
        $"Stair at {start}");

static void CheckHouse(int id, Rectangle room)
{
    Rectangle hall = room;
    hall.Inflate(-5, -5);
    Point door = HarborCity.Door(id), entry = HarborCity.Entry(id), resident = HarborCity.Resident(id);
    Rectangle projected = hall;
    projected.Offset(door.X - entry.X, door.Y - entry.Y);
    Require(projected == HarborCity.Cutaway(id), $"Cutaway alignment {id}");
    Rectangle visitor = new(entry.X * 16 - 2, entry.Y * 16 - 42, 20, 42);
    Require(HarborCity.VisibleInterior(id, visitor) == hall, $"Cutaway frame {id}");
    Main.tile[entry.X, entry.Y].ClearTile();
    Require(HarborCity.VisibleInterior(id, visitor) == room && HarborCity.Intact(id), $"Recess visibility {id}");
    Main.tile[entry.X, entry.Y].ResetToType(TileID.MarbleBlock);
    var house = HarborCity.Building(id);
    var art = new HarborFacade(id);
    Require(art.Width == (house.Radius * 2 + 1) * 8 && art.Height >= (house.Crown + house.Front.Height) * 8 &&
        art.Pixels.Length == art.Width * art.Height && Array.Exists(art.Pixels, p => p.A == 0) &&
        Array.FindIndex(art.Pixels, (art.Height - house.Front.Height * 8) * art.Width, p => p.A != 255) < 0,
        $"Facade {id}");
    for (int x = room.Left; x < room.Right; x++)
    for (int y = room.Top; y < room.Bottom; y++)
    {
        Tile tile = Main.tile[x, y];
        if (!hall.Contains(x, y))
            Require(tile.HasTile && tile.TileType == TileID.MarbleBlock && tile.WallType == WallID.GraniteBlock,
                $"Interior detail outside hall {id}");
        else if (y >= entry.Y - 4 && (Math.Abs(x - entry.X) <= 3 || Math.Abs(x - resident.X) <= 1))
            Require(!tile.HasTile, $"Door or resident blocked {id}");
    }
    Require(Walk(entry.ToWorldCoordinates(8, 0), Math.Sign(resident.X - entry.X), 32) ==
        resident.ToWorldCoordinates(8, 0), $"Walk to resident {id}");
    for (int floor = hall.Bottom; floor - 12 > hall.Top; floor -= 12)
    {
        int x = hall.Left;
        while (x < hall.Right && Main.tile[x, floor - 1].Slope == SlopeType.Solid)
            x++;
        Require(x < hall.Right && Main.tile[x, floor - 1].TileType == TileID.Platforms, $"First step {id}/{floor}");
        int dir = Main.tile[x, floor - 1].Slope == SlopeType.SlopeDownRight ? 1 : -1;
        Require(Walk(new((x - 2 * dir) * 16 + 8, floor * 16), dir, 88).Y <= (floor - 12) * 16,
            $"Indoor stair {id}/{floor}");
    }
}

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
    WorldGen.RangeFrame(room.Left, room.Top, room.Right, room.Bottom);
    Require(HarborCity.Intact(i), $"House {i} damaged on generation");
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

var world = new TagCompound
{
    ["HarborVersion"] = 1, ["Closed"] = 1024, ["Built"] = true, ["Core"] = true,
    ["Sail"] = (byte)2, ["Hull"] = (byte)2, ["Wear"] = (byte)1
};
system.LoadWorldData(world);
var saved = new TagCompound();
system.SaveWorldData(saved);
system.ClearWorld();
system.LoadWorldData(saved);
Require(saved.GetInt("HarborVersion") == 1 && HarborSystem.LegacyRooms &&
    HarborCity.Interior(0) == new Rectangle(2291, 136, 79, 44) && HarborCity.Entry(0) == new Point(2303, 175),
    "Legacy room layout");
Require(HarborSystem.Built && HarborSystem.Core && HarborSystem.Broken(10) && HarborSystem.Sail == 2, "Save/load");
void CheckWorldData(bool legacy)
{
    using var bytes = new MemoryStream();
    using var writer = new BinaryWriter(bytes);
    system.NetSend(writer);
    bytes.Position = 0;
    system.ClearWorld();
    system.NetReceive(new BinaryReader(bytes));
    Require(bytes.Position == bytes.Length && HarborSystem.Core && HarborSystem.Broken(10) &&
        HarborSystem.LegacyRooms == legacy, "WorldData");
}
CheckWorldData(true);
saved["HarborVersion"] = 2;
system.LoadWorldData(saved);
Require(!HarborSystem.LegacyRooms, "Current room layout");
a.Shore(0);
b.Shore(0);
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

CheckWorldData(false);
Main.netMode = NetmodeID.MultiplayerClient;
static void Visit(params byte[] payload) =>
    HarborPackets.Handle(new BinaryReader(new MemoryStream(payload)), 0, PacketType.HarborVisit, payload.Length + 1);
static void DoorVisit(byte encodedRoom, Vector2 feet, byte flags = 6, byte region = 0) =>
    Visit([0, encodedRoom, region, flags, .. BitConverter.GetBytes(feet.X), .. BitConverter.GetBytes(feet.Y)]);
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
    foreach (string module in new[] { "Harbor", "HarborResidents", "Subworlds" })
        Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.{module}.hjson");
Console.WriteLine("PASS  Star Sea bounds, world load, night scan, saved layers, sky and prism, return gate and cooldown, localization, street and indoor stairs, star tide, 14 facades and cutaways, door camera and packets, both save layouts, two travellers, currents and three routes");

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
