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
Require(Main.worldSurface >= HarborMap.Floor && Main.worldSurface < Main.rockLayer &&
    Main.rockLayer < Main.UnderworldLayer, "Star Sea layers must fit inside the world");
var layers = (Main.worldSurface, Main.rockLayer);
Main.worldSurface = 2650;
Main.rockLayer = 2750;
starSea.PostReadFile();
Require((Main.worldSurface, Main.rockLayer) == layers, "Invalid saved Star Sea layers");
WorldGen.Hooks.WorldLoaded();
WorldGen.RangeFrame(HarborMap.Left - 1, 700, HarborMap.Right + 1, HarborMap.Ground + 1);
Require(StarTide.Submerged(new Vector2(Main.spawnTileX * 16, (Main.spawnTileY - 1) * 16)), "Stranding");
Require((Main.spawnTileX, Main.spawnTileY) == (2756, 1052), "Thousand Sails spawn");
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
Require(!StarTide.Submerged(new Vector2(7200 * 16, 1060 * 16)), "Tide outside coast");
Require(!Main.tile[7200, 1200].HasTile && !Main.tile[3550, 1700].HasTile, "Reserved terrain");

// Walk every public flight using vanilla collision with only horizontal input.
foreach ((int start, int floor, int dir) in new (int, int, int)[]
{
    (2920,1044,1), (3088,1044,1), (3208,1044,1), (3274,1044,1),
    (3025,1044,-1), (3192,1044,-1), (3461,1044,-1), (2966,1008,1),
    (3049,1008,1), (3132,1008,1), (3349,1008,-1), (3047,972,1), (3308,972,-1)
})
{
    Vector2 position = new(start * 16 - 40 * dir - 2, floor * 16 - 42);
    Vector2 velocity = Vector2.Zero;
    float speed = 1, offset = 0;
    for (int frame = 0; frame < 224; frame++)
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
    Require(position.Y + 42 <= (floor - 36) * 16, $"Stair at {start}");
}

var b = MakePlayer(1);
var guard = new HarborRoomGuard();
for (byte i = 0; i < HarborMap.Count; i++)
{
    Rectangle room = HarborCity.Interior(i);
    WorldGen.RangeFrame(room.Left, room.Top, room.Right, room.Bottom);
    Require(HarborCity.Intact(i), $"House {i} damaged on generation");
    Require(a.FindFloor(HarborCity.Door(i), out Vector2 street), $"Street {i}");
    Require(a.FindFloor(HarborCity.Entry(i), out Vector2 entry), $"Door {i}");
    a.Player.position = street;
    a.Delay = 0;
    HarborSystem.Handle(a.Player, HarborAction.Door, i);
    Require(a.Room == i && a.Player.position == entry, $"Enter {i}");
    b.Enter((i + 1) % HarborMap.Count);
    Require(b.Room >= 0 && b.Room != a.Room, "Different rooms");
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
    b.Leave();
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
Require(HarborSystem.Built && HarborSystem.Core && HarborSystem.Broken(10) && HarborSystem.Sail == 2, "Save/load");
a.Shore(0);
b.Shore(0);
foreach (byte dst in new byte[] { 1, 2, 0 })
{
    var (west, east) = HarborMap.Limits(a.Region);
    foreach (int x in new[] { west + 79, east - 79 })
    {
        a.Player.Center = new Vector2(x * 16, (HarborMap.Sea - 3) * 16);
        a.Constrain();
        Require(Math.Abs(a.Player.Center.X - x * 16) == HarborMap.Loop * 16 && !a.Sailing, "Current");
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

using var bytes = new MemoryStream();
using var writer = new BinaryWriter(bytes);
system.NetSend(writer);
bytes.Position = 0;
system.ClearWorld();
system.NetReceive(new BinaryReader(bytes));
Require(bytes.Position == bytes.Length && HarborSystem.Core && HarborSystem.Broken(10), "WorldData");
Main.netMode = NetmodeID.MultiplayerClient;
static void Visit(params byte[] payload) =>
    HarborPackets.Handle(new BinaryReader(new MemoryStream(payload)), 0, PacketType.HarborVisit, payload.Length + 1);
Visit(0, 6, 0, 2);
Require(a.Room == 5, "Visit reply");
Visit(0, 12, 2, 3);
Visit(0, 12, 0);
Visit(0, 12, 0, 255);
Visit(0, 15, 0, 2);
Require(a.Room == 5, "Malformed visit");
foreach (string lang in new[] { "zh-Hans", "en-US" })
    foreach (string module in new[] { "Harbor", "HarborResidents", "Subworlds" })
        Hjson.HjsonValue.Load($"Localization/{lang}/Mods.FracturedRefrain.{module}.hjson");
Console.WriteLine("PASS  Star Sea generation, world load, night scan, saved layers, sky and prism to Thousand Sails, return gate and cooldown, localization, stairs, star tide, reserved terrain, 14 houses, saved state, two travellers, currents and three routes");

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
