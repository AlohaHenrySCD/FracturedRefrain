// Run real NPC and projectile hooks and inspect FNA's queued sprites without a graphics device.
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Armor;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

static T Empty<T>() where T : class
{
    T value = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    GC.SuppressFinalize(value);
    return value;
}

const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
static Asset<Texture2D> Texture(int width, int height)
{
    var texture = Empty<Texture2D>();
    typeof(Texture2D).GetProperty("Width").SetValue(texture, width);
    typeof(Texture2D).GetProperty("Height").SetValue(texture, height);
    var asset = Empty<Asset<Texture2D>>();
    typeof(Asset<Texture2D>).GetMethod("SubmitLoadedContent", instance).Invoke(asset, new object[] { texture, null });
    return asset;
}

Terraria.Program.SavePath = AppContext.BaseDirectory;
Main.dedServ = Main.gameMenu = true;
Main.netMode = NetmodeID.Server;
var boss = new ClockworkRabbitBoss();
var npc = Main.npc[0] = new NPC { active = true };
typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(boss, npc);
typeof(NPC).GetProperty("ModNPC").SetValue(npc, boss);
npc.ai[3] = 71;
var hazard = new RabbitHazard();
var p = new Projectile();
typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(hazard, p);
hazard.SetDefaults();
p.ai[1] = 71;
p.ai[2] = 256 + 32;
p.Center = new Vector2(1840, 960);
Main.screenPosition = new Vector2(1010.25f, 474.5f);
Color light = Color.Black;
Check(hazard.CanDamage() == null && !hazard.PreDraw(ref light), "server must not need graphics");

var button = new RabbitButton();
var buttonShot = new Projectile();
typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(button, buttonShot);
button.SetDefaults();
buttonShot.ai[1] = 71;
var launch = typeof(RabbitButton).GetMethod("Launch", BindingFlags.Static | BindingFlags.NonPublic);
Vector2 initial = new(4.5f, -6);
buttonShot.velocity = (Vector2)launch.Invoke(null, new object[] { initial });
for (int age = 1; age <= 112; age++)
{
    button.AI();
    buttonShot.position += buttonShot.velocity;
    float t = age * 1.2f;
    Vector2 expected = initial * t + Vector2.UnitY * (.13f * t * (t + 1));
    Check(Vector2.Distance(buttonShot.position, expected) < .01f, "button arc");
    Check((button.CanDamage() != false) == (age >= 10 && age < 104), "button safety window");
}
buttonShot.velocity.Y = 0;
Check(!button.OnTileCollide(new(buttonShot.velocity.X, 15)) && Math.Abs(buttonShot.velocity.Y + 6.6f) < .001f,
    "button bounce cap");

Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
TextureAssets.Projectile = new[] { Texture(36, 38) };
TextureAssets.MagicPixel = Texture(2, 2);
// In Texture sort mode FNA keeps the local positions, widths and rotations until End.
var batch = Main.spriteBatch = Empty<SpriteBatch>();
static FieldInfo Field(string name) => typeof(SpriteBatch).GetField(name, instance);
Field("beginCalled").SetValue(batch, true);
Field("sortMode").SetValue(batch, SpriteSortMode.Texture);
Array Buffer(string name)
{
    FieldInfo field = Field(name);
    Array buffer = Array.CreateInstance(field.FieldType.GetElementType(), 512);
    field.SetValue(batch, buffer);
    return buffer;
}
Buffer("vertexInfo");
var textures = (Texture2D[])Buffer("textureInfo");
var sprites = Buffer("spriteInfos");
var count = Field("numSprites");
int Draw()
{
    count.SetValue(batch, 0);
    Check(!hazard.PreDraw(ref light), "default drawing leaked");
    return (int)count.GetValue(batch);
}
bool Hit(int x, int y) => hazard.Colliding(default, new Rectangle((int)p.Center.X + x, (int)p.Center.Y + y, 1, 1)) == true;

int maxDial = 0, maxHands = 0;
foreach (bool loaded in new[] { false, true })
{
    if (loaded)
    {
        typeof(ModVfxAssets).GetProperty("MeteorStreak").SetValue(null, Texture(256, 64));
        typeof(ModVfxAssets).GetProperty("StarFlare4Pt").SetValue(null, Texture(256, 256));
    }
    foreach (var (shape, warning, life, segments) in new[] { (1, 32, 42, 48), (2, 42, 126, 2) })
    {
        // Start from a mid-sweep packet, jump back, then traverse all ages including expiry.
        for (int step = -1; step <= life; step++)
        {
            int age = step < 0 ? life - 3 : step;
            p.ai[2] = shape * 256 + age;
            bool hot = age >= warning && age < life;
            string frame = $"shape {shape}, age {age}, VFX {loaded}";
            Check(hazard.CanDamage() == (hot ? (bool?)null : false), "damage " + frame);
            int n = Draw();
            if (age == life)
            {
                Check(n == 0, "lingering hazard " + frame);
                continue;
            }
            if (shape == 1) maxDial = Math.Max(maxDial, n);
            else maxHands = Math.Max(maxHands, n);
            int bands = 0, arrows = 0, glints = 0;
            for (int s = 0; s < n; s++)
            {
                object sprite = sprites.GetValue(s);
                T Read<T>(string name) => (T)sprite.GetType().GetField(name, instance).GetValue(sprite);
                Color tint = Read<Color>("color");
                float width = Read<float>("destinationH");
                float length = Read<float>("destinationW");
                bool red = tint == new Color(251, 54, 35);
                bool gold = tint.R == 255 && tint.A == 255 && tint.B <= 152;
                Vector2 a = new Vector2(Read<float>("destinationX"), Read<float>("destinationY")) + Main.screenPosition - p.Center;
                Vector2 b = a + length * new Vector2(Read<float>("rotationCos"), Read<float>("rotationSin"));
                if (loaded && shape == 1 && !hot && textures[s] == ModVfxAssets.StarFlare4Pt.Value)
                {
                    glints++;
                    if (age % 8 == 0)
                    {
                        Vector2 clock = (-MathHelper.PiOver2 * (1 + age / 8)).ToRotationVector2() * 108;
                        Check(Vector2.Distance(a, clock) < 0.01f, "counterclockwise rewind " + frame);
                    }
                }
                if (shape == 2 && gold && length < 100)
                {
                    Check(a.X * a.Y > 0 && a.X * (a.Y - b.Y) > 0, "clockwise arrow " + frame);
                    arrows++;
                    continue;
                }
                if (!red && !gold) continue;
                Check(red == hot && (hot ? Math.Abs(width - 10) < 0.01f : width >= 3 && width <= 6), "band " + frame);
                Check(Read<float>("originX") == 0 && Math.Abs(Read<float>("originY") - 0.5f) < 0.001f, "anchor " + frame);
                float turn = Math.Max(0, age - 42) * MathHelper.Pi / 84 + bands * MathHelper.Pi;
                Vector2 Expected(int i) => (i * MathHelper.TwoPi / 48).ToRotationVector2() * 108;
                Vector2 from = shape == 1 ? Expected(bands) : turn.ToRotationVector2() * 48;
                Vector2 to = shape == 1 ? Expected(bands + 1) : turn.ToRotationVector2() * (bands == 0 ? 420 : 300);
                Check(Vector2.Distance(a, from) < 0.01f && Vector2.Distance(b, to) < 0.01f, "geometry " + frame);
                Vector2 mid = (a + b) / 2;
                Check(Hit((int)mid.X, (int)mid.Y), "visible band missed collision " + frame);
                bands++;
            }
            Check(bands == segments && !Hit(0, 0), "missing band or blocked hub " + frame);
            Check(arrows == (shape == 2 && !hot ? 8 : 0), "arrow timing " + frame);
            if (loaded && shape == 1 && !hot) Check(glints == 1, "dial glint " + frame);
            if (shape == 1)
                Check(!Hit(100, 0) && !Hit(116, 0), "dial safe sides");
            else if (age == 42)
                Check(!Hit(46, 0) && Hit(50, 4) && !Hit(50, 6) && !Hit(421, 0) && !Hit(-302, 0), "sweep bounds");
        }
    }
}

p.ai[2] = 512 + 41;
hazard.AI();
Check(hazard.CanDamage() == null, "first live sweep tick");
npc.ai[3]++;
Check(Draw() == 0 && hazard.CanDamage() == false, "reused owner slot");
npc.ai[3]--;
p.ai[2] = 33;
Check(Draw() == 3 && Array.IndexOf(textures, TextureAssets.MagicPixel.Value, 0, 3) < 0 && Hit(0, -200) && !Hit(8, -200), "sewing needle");

// Exclude test reflection, JIT and the batch reset from the measured region.
long allocated = 0;
foreach (int age in new[] { 256 + 15, 256 + 32, 512 + 40, 512 + 82 })
{
    p.ai[2] = age;
    Draw();
    for (int i = 0; i < 256; i++)
    {
        count.SetValue(batch, 0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        hazard.PreDraw(ref light);
        allocated += GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
Console.WriteLine($"Peak sprites: dial {maxDial}, hands {maxHands}. 1024 draws: {allocated} allocated bytes.");
Check(maxDial <= 150 && maxHands <= 32 && allocated == 0, "draw budget");

// Replay a received jump with no prior frames. The forward wind-up has no ghosts.
var sheet = Texture(224, 832);
const BindingFlags shared = BindingFlags.Static | BindingFlags.NonPublic;
typeof(ClockworkRabbitBoss).GetField("gentleman", shared).SetValue(null, sheet);
var key = Texture(36, 26);
typeof(ClockworkRabbitBoss).GetField("windingKey", shared).SetValue(null, key);
TextureAssets.Npc = new[] { Texture(36, 38) };
var path = (Vector2[])typeof(ClockworkRabbitBoss).GetField("path", instance).GetValue(boss);
path[2] = p.Center;
path[3] = p.Center + new Vector2(256, 0);
int RabbitDamage(string name) => 6 * (int)typeof(ClockworkRabbitBoss).GetField(name, shared).GetRawConstantValue();
Check(RabbitDamage("NeedleDamage") == 66 && RabbitDamage("ButtonDamage") == 78 &&
    RabbitDamage("DialDamage") == 78 && RabbitDamage("HandsDamage") == 84, "Master rabbit hazards");
foreach (bool fast in new[] { false, true })
{
    typeof(ClockworkRabbitBoss).GetField("overloaded", instance).SetValue(boss, fast);
    int ReadTime(string name) => (int)typeof(ClockworkRabbitBoss).GetProperty(name, instance).GetValue(boss);
    npc.ai[2] = 1;
    Check(ReadTime("MoveTime") == (fast ? 15 : 18) && ReadTime("WarnTime") == (fast ? 38 : 48), "dash");
    npc.ai[2] = 3;
    Check(ReadTime("MoveTime") == (fast ? 33 : 42) && ReadTime("WarnTime") == (fast ? 34 : 42), "pounce");
    Check(ReadTime("HopFlight") == (fast ? 17 : 22), "spring pursuit");
}
foreach (var (beat, segment, ghosts) in new[] { (1, -3, 3), (2, -3, 2), (1, 3, 0), (2, 3, 0) })
{
    npc.ai[0] = beat;
    npc.ai[1] = 16;
    npc.ai[2] = segment;
    count.SetValue(batch, 0);
    boss.PreDraw(batch, Main.screenPosition, Color.White);
    Check(Array.IndexOf(textures, TextureAssets.MagicPixel.Value, 0, (int)count.GetValue(batch)) < 0, "hard preview");
    int bodies = 0;
    for (int i = 0; i < (int)count.GetValue(batch); i++)
    {
        if (textures[i] != sheet.Value) continue;
        if (++bodies > ghosts) continue;
        object sprite = sprites.GetValue(i);
        float Read(string name) => (float)sprite.GetType().GetField(name, instance).GetValue(sprite);
        float t = (10 + 3 * (bodies - 1)) / (beat == 1 ? 32f : 33f);
        Vector2 expected = path[3] + new Vector2(-256 * t, 28 - 704 * t * (1 - t));
        Vector2 feet = Main.screenPosition + new Vector2(Read("destinationX"), Read("destinationY"));
        Check(Vector2.Distance(feet, expected) < 0.01f, "off-route ghost");
    }
    Check(bodies == ghosts + 1, "wrong ghost count");
}
// Slot zero draws before the rabbit. The real key must still appear above its coat.
var spring = new RabbitSpring();
var target = new NPC { active = true };
typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(spring, target);
typeof(NPC).GetProperty("ModNPC").SetValue(target, spring);
spring.SetDefaults();
Main.npc[0] = target;
Main.npc[1] = npc;
Array.Fill(Main.npc, new NPC(), 2, Main.maxNPCs - 2);
target.whoAmI = 0;
npc.whoAmI = 1;
target.ai[0] = npc.whoAmI;
target.ai[1] = npc.ai[3];
npc.ai[0] = 5; // ChaseKey
npc.ai[2] = 0;
path[0] = p.Center - new Vector2(240, 0);
target.Center = p.Center;
npc.Bottom = p.Center + new Vector2(0, 28);
var endpoint = typeof(ClockworkRabbitBoss).GetField("key", instance);
endpoint.SetValue(boss, p.Center + new Vector2(320, 0));
for (int i = 0; i < target.oldPos.Length; i++)
    target.oldPos[i] = target.position - new Vector2(i * 10, i * 3);
Main.player[0] = Empty<Player>();
Main.player[0].active = true;
var shot = new Projectile { friendly = true, owner = 0 };
int DrawBoss(int age)
{
    npc.ai[1] = age;
    count.SetValue(batch, 0);
    Check(!spring.PreDraw(batch, Main.screenPosition, Color.White), "duplicate key");
    Check(!boss.PreDraw(batch, Main.screenPosition, Color.White), "duplicate rabbit");
    return (int)count.GetValue(batch);
}
T Sprite<T>(int i, string name)
{
    object sprite = sprites.GetValue(i);
    return (T)sprite.GetType().GetField(name, instance).GetValue(sprite);
}
Vector2 Position(int i) => Main.screenPosition + new Vector2(Sprite<float>(i, "destinationX"), Sprite<float>(i, "destinationY"));
bool IsTrail(int i) => textures[i] == ModVfxAssets.MeteorStreak.Value && Sprite<Color>(i, "color").A == 0;
// Reconstruct the turnaround on an arbitrary first snapshot. The feet stay planted.
ContentInstance.Register(button);
npc.ai[0] = 3;
npc.ai[2] = 4;
path[4] = path[3] + new Vector2(256, 0);
float LeanAt(int age)
{
    int n = DrawBoss(age);
    int body = Array.IndexOf(textures, sheet.Value, 0, n);
    Check(body >= 0 && Vector2.Distance(Position(body), npc.Bottom) < 0.01f, "turnaround foot drift");
    return Sprite<float>(body, "rotationSin");
}
float held = LeanAt(8);
Check(LeanAt(0) == 0 && LeanAt(7) < held && LeanAt(15) < held && LeanAt(23) < 0, "reverse beat");
for (int age = 8; age <= 14; age++)
    Check(LeanAt(age) == held, "six ticks at rest");
npc.ai[0] = 5;
npc.ai[2] = 0;
int maxSpring = 0;
foreach (bool fast in new[] { false, true })
{
    typeof(ClockworkRabbitBoss).GetField("overloaded", instance).SetValue(boss, fast);
    int end = fast ? 76 : 91;
    // Replay authority movement until just before the server starts the next round.
    Main.netMode = NetmodeID.Server;
    npc.target = 0;
    int beat = fast ? 20 : 25;
    Vector2 planted = default;
    for (int age = 1; age < end; age++)
    {
        npc.ai[1] = age - 1;
        boss.AI();
        int remaining = end - age;
        if (remaining % beat == 3) planted = npc.Bottom;
        if (remaining % beat < 3)
            Check(Vector2.Distance(npc.Bottom, planted) < .01f, "three planted ticks after a spring hop");
    }
    Check(Vector2.Distance(npc.Bottom, (Vector2)endpoint.GetValue(boss) + Vector2.UnitY * 28) < .01f,
        "spring chase finishes at the key");
    npc.Bottom = p.Center + new Vector2(0, 28);
    Main.netMode = NetmodeID.MultiplayerClient;
    for (int age = 0; age <= end; age++)
    {
        int n = DrawBoss(age);
        maxSpring = Math.Max(maxSpring, n);
        bool open = age >= 10 && age < end;
        Check(spring.CanBeHitByItem(null, null) == (open ? (bool?)null : false), "melee gate");
        Check(spring.CanBeHitByProjectile(shot) == (open ? (bool?)null : false), "shot gate");
        shot.minion = true;
        Check(spring.CanBeHitByProjectile(shot) == false, "minion bypass");
        shot.minion = false;
        shot.sentry = true;
        Check(spring.CanBeHitByProjectile(shot) == false, "sentry bypass");
        shot.sentry = false;
        int teeth = 0, body = -1, liveKey = -1, trails = 0;
        for (int i = 0; i < n; i++)
        {
            Check(textures[i] != TextureAssets.MagicPixel.Value, "hard chase line");
            if (textures[i] == sheet.Value) body = i;
            if (textures[i] == key.Value && Position(i) == target.Center) liveKey = i;
            if (textures[i] == ModVfxAssets.StarFlare4Pt.Value) teeth++;
            if (IsTrail(i)) trails++;
        }
        Check(teeth == (open ? 2 : 0) && (trails > 0) == open, $"teeth and trail at {age}/{end}");
        Check(body >= 0 && (age < end ? liveKey > body : n == 1), "overlap or false stall on miss");
    }
}
target.ai[1]++;
int stale = DrawBoss(10);
Check(Array.IndexOf(textures, key.Value, 0, stale) < 0, "stale encounter key");
target.ai[1]--;
foreach (bool[] tagged in new[] { ProjectileID.Sets.MinionShot, ProjectileID.Sets.SentryShot })
{
    shot.type = Array.IndexOf(tagged, true);
    Check(shot.type >= ProjectileID.None && spring.CanBeHitByProjectile(shot) == false, "tagged projectile bypass");
}
spring.CheckDead();
Check(npc.ai[0] == 5 && (Vector2)endpoint.GetValue(boss) != target.Center, "client predicted success");
Main.netMode = NetmodeID.Server;
Check(DrawBoss(9) == 0, "server key rendering");
spring.CheckDead();
Check(npc.ai[0] == 5, "early strike");
Check(DrawBoss(10) == 0, "server key rendering");
spring.CheckDead();
Check(npc.ai[0] == 6 && npc.ai[1] == 0 && (Vector2)endpoint.GetValue(boss) == target.Center, "accepted strike");
npc.ai[1] = 1;
spring.CheckDead();
Check(npc.ai[1] == 1, "duplicate strike reset the clock");
Main.netMode = NetmodeID.MultiplayerClient;
target.active = false;
for (int age = 0; age <= 135; age++)
{
    int n = DrawBoss(age);
    int hands = 0, keys = 0, trails = 0;
    for (int i = 0; i < n; i++)
    {
        if (textures[i] == key.Value)
        {
            keys++;
            Check(age == 0 ? Position(i) == target.Center : Position(i).X < target.Center.X, "recoil origin or direction");
        }
        if (IsTrail(i))
        {
            trails++;
            Check(Sprite<float>(i, "rotationCos") < 0, "outbound recoil trail");
        }
        Color tint = Sprite<Color>(i, "color");
        if (tint != Color.Crimson && tint != new Color(255, 204, 86)) continue;
        hands++;
        Check((age >= 60) == (tint == Color.Crimson), "final second");
        if (age <= 6 || age >= 12)
        {
            Vector2 expected = -Vector2.UnitY.RotatedBy((age <= 6 ? 0 : age) / 120f * MathHelper.TwoPi);
            Vector2 direction = new(Sprite<float>(i, "rotationCos"), Sprite<float>(i, "rotationSin"));
            Check(Vector2.Distance(expected, direction) < 0.001f, "clock catch or countdown");
        }
    }
    Check(keys == (age < 24 ? 1 : 0) && hands == (age < 120 ? 1 : 0), $"stall age {age}");
    Check((trails > 0) == (age > 0 && age < 24), $"recoil trail at {age}");
}
new ModVfxAssets().Unload();
Check(DrawBoss(59) == 4 && DrawBoss(60) == 4, "missing fallback clock");
npc.ai[0] = 5;
target.active = true;
Array.Clear(target.oldPos);
int closed = DrawBoss(9);
Check(DrawBoss(10) == closed + 4, "missing fallback teeth");
Console.WriteLine($"Peak chase sprites: {maxSpring}. Both chase speeds and 120 stall ticks passed.");
Main.npc[0] = npc;
Main.npc[1] = target;
npc.whoAmI = 0;
boss.Unload();
p.ai[2] = 512 + 45;
Check(Draw() > 0, "missing fallback after VFX unload");

// Exercise the three reward weapons without a graphics device or any prior draw history.
var thrust = new HourThrust();
var dial = new OrreryDial();
var guard = new GuardBellMinion();
Main.netMode = NetmodeID.Server;
foreach (ModProjectile weapon in new ModProjectile[] { thrust, dial, guard })
{
    var projectile = new Projectile { owner = 0, velocity = Vector2.UnitX };
    typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(weapon, projectile);
    weapon.SetDefaults();
    projectile.Center = p.Center;
    count.SetValue(batch, 0);
    Check(!weapon.PreDraw(ref light) && (int)count.GetValue(batch) == 0, "server weapon sprites");
}
Main.netMode = NetmodeID.MultiplayerClient;
TextureAssets.Item = new[] { Texture(2, 2), Texture(56, 58), Texture(40, 54), Texture(28, 28), Texture(28, 28) };
void Register(ModItem item, int id)
{
    typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(item, new Item { type = id });
    ContentInstance.Register(item);
}
Register(new HourRapier(), 1);
Register(new PocketOrrery(), 2);
Register(new ClockCoat(), 3);
Register(new BellMask(), 4);
typeof(ModVfxAssets).GetProperty("MeteorStreak").SetValue(null, Texture(256, 64));
typeof(ModVfxAssets).GetProperty("StarFlare4Pt").SetValue(null, Texture(256, 256));
typeof(ModVfxAssets).GetProperty("BloomCircle").SetValue(null, Texture(256, 256));
int peak = 0;
int WeaponDraw(ModProjectile weapon)
{
    count.SetValue(batch, 0);
    weapon.PreDraw(ref light); // Warm the JIT and tML's per-item type cache.
    count.SetValue(batch, 0);
    long before = GC.GetAllocatedBytesForCurrentThread();
    bool vanilla = weapon.PreDraw(ref light);
    Check(GC.GetAllocatedBytesForCurrentThread() == before, "weapon draw allocation");
    int n = (int)count.GetValue(batch);
    Check(!vanilla && n is > 0 and <= 20 && Array.IndexOf(textures, TextureAssets.MagicPixel.Value, 0, n) < 0,
        "weapon draw budget or hard line");
    peak = Math.Max(peak, n);
    return n;
}
int FindItem(int id, int n) => Array.LastIndexOf(textures, TextureAssets.Item[id].Value, n - 1, n);
foreach (int tick in new[] { 4, 5 })
{
    thrust.Projectile.ai[0] = tick;
    for (int left = 10; left > 0; left--)
    {
        thrust.Projectile.timeLeft = left;
        int blade = FindItem(1, WeaponDraw(thrust));
        bool live = tick != 5 || left <= 5;
        Check(blade >= 0 && (thrust.CanDamage() != false) == live, "fifth thrust timing");
        float reach = tick == 5 ? 96 : 76 * (.6f + .4f * MathF.Sin(MathHelper.Pi * left / 10));
        Check((Vector2.Distance(Position(blade), p.Center + Vector2.UnitX * reach) < .01f) == live, "thrust tip");
    }
}
Main.player[0].mount = new Mount();
for (int age = 1; age <= 44; age++)
{
    dial.AI();
    int n = WeaponDraw(dial);
    if (age < 39)
    {
        Vector2 axis = ((age <= 26 ? age : 52 - age) * .46f).ToRotationVector2();
        Vector2 hand = p.Center + Math.Min(64, 10 + 3 * age) * axis;
        Check(FindItem(2, n) >= 0 && Vector2.Distance(Position(FindItem(1, n)), hand) < .01f, "watch pivot and hand");
        continue;
    }
    int rim = 0;
    for (int i = 0; i < n; i++)
        if (textures[i] == ModVfxAssets.StarFlare4Pt.Value && Math.Abs(Vector2.Distance(Position(i), p.Center) - 76) < .01f)
            rim++;
    Check(FindItem(2, n) < 0 && rim == 7, "burst radius");
}
guard.Projectile.ai[1] = 1;
foreach (int marked in new[] { 0, 1, 2 })
{
    guard.Projectile.ai[2] = marked;
    for (int beat = 0; beat < 30; beat++)
    {
        guard.Projectile.ai[0] = beat;
        int n = WeaponDraw(guard);
        bool strike = beat is >= 13 and <= 21;
        Check(FindItem(3, n) >= 0 && FindItem(4, n) >= 0 && FindItem(1, n) >= 0, "guard assembly");
        Check(IsTrail(0) == strike && (guard.CanDamage() != false) == strike, "guard lunge window");
        Color tint = Sprite<Color>(0, "color");
        Check((tint.R > tint.B) == (strike && marked == 1), "stale heavy mark");
    }
}
int beforeHit = WeaponDraw(guard);
guard.OnHitNPC(npc, default, 22);
Check(WeaponDraw(guard) == beforeHit + 2, "local contact flash");
int burst = WeaponDraw(dial);
dial.OnHitNPC(npc, default, 28);
Check(WeaponDraw(dial) == burst + 2, "burst hit flash");
// Reuse this graphics-free FNA harness for the other pre-Skeletron boss.
CheckLoongStage();
new ModVfxAssets().Unload();
Check(WeaponDraw(dial) == 7, "burst without VFX");
Console.WriteLine($"Peak reward weapon sprites: {peak}. Thrust, reversal, burst and guard beats passed.");

void CheckLoongStage()
{
    var dragon = new AzureLoong();
    var head = new NPC { active = true, target = 0, width = 144, height = 104, Center = p.Center };
    typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(dragon, head);
    var pose = typeof(AzureLoong).GetMethod("BuildPose", instance);
    foreach (string name in new[] { "scales", "giltScales", "plume", "leg", "talon", "mist", "diveHead", "roarHead", "glowMask", "thunderOrb" })
        typeof(AzureLoong).GetField(name, shared).SetValue(null, Texture(160, 64));
    Texture2D Art(string name) => ((Asset<Texture2D>)typeof(AzureLoong).GetField(name, shared).GetValue(null)).Value;
    Main.GameViewMatrix = new Terraria.Graphics.SpriteViewMatrix(null);
    Main.screenWidth = 1280;
    Main.screenHeight = 720;
    Main.GameViewMatrix.SetViewportOverride(new Viewport(0, 0, 1280, 720));
    Main.player[0].active = true;
    var cloud = Art("mist");
    int maxDraw = 0;
    int Frame(int state, int tick, bool charged = false)
    {
        head.ai[0] = state;
        head.ai[1] = tick;
        head.ai[2] = charged ? 1 : 0;
        head.ai[3] = tick;
        if (state != 6)
            pose.Invoke(dragon, new object[] { head.Center });
        count.SetValue(batch, 0);
        Check(!dragon.PreDraw(batch, Main.screenPosition, Color.White), "dragon default draw");
        int n = (int)count.GetValue(batch);
        Check(Array.IndexOf(textures, TextureAssets.MagicPixel.Value, 0, n) < 0, "hard lightning stroke");
        maxDraw = Math.Max(maxDraw, n);
        return n;
    }

    void CheckJoin(int state, int tick, bool thunder, bool roar, bool clouds)
    {
        head.ai[0] = state;
        head.ai[1] = tick;
        typeof(AzureLoong).GetMethod("StartWatching", instance).Invoke(dragon, null);
        bool Played(string name) => (bool)typeof(AzureLoong).GetField(name, instance).GetValue(dragon);
        Check(Played("thunderPlayed") == thunder && Played("roarPlayed") == roar &&
            Played("cloudsSpoken") == clouds, "late join cue replay");
    }
    CheckJoin(0, 2, false, false, false);
    CheckJoin(0, 20, true, false, false);
    CheckJoin(0, 51, true, true, false);
    CheckJoin(4, 12, true, true, true);
    Main.netMode = NetmodeID.Server;
    Check(Frame(4, 85) == 0, "dedicated server storm");
    Main.netMode = NetmodeID.MultiplayerClient;
    Check(Array.IndexOf(textures, Art("roarHead"), 0, Frame(0, 37)) < 0, "early reveal");
    Check(Array.IndexOf(textures, Art("roarHead"), 0, Frame(0, 50)) >= 0, "missing roar");
    foreach (float zoom in new[] { 1f, 1.5f, 2f })
    {
        Main.GameViewMatrix.Zoom = new Vector2(zoom);
        for (int tick = 0; tick < 480; tick++)
        {
            int n = Frame(4, tick);
            bool flash = tick is >= 85 and < 95 or >= 215 and < 225 or >= 345 and < 355;
            Check((Array.IndexOf(textures, ModVfxAssets.StarFlare4Pt.Value, 0, n) >= 0) == flash, "storm lock beat");
            for (int i = 0; i < n; i++)
            {
                if (textures[i] != cloud) continue;
                float bottom = Sprite<float>(i, "destinationY") + Sprite<float>(i, "destinationH") / 2;
                Check((bottom - 360) * zoom <= -180, "cloud bank covers arena");
            }
        }
    }
    for (int tick = 0; tick < 150; tick++)
    {
        int n = Frame(1, tick, true);
        bool gold = Array.IndexOf(textures, Art("giltScales"), 0, n) >= 0;
        Check(gold == (tick >= 20 && tick < 112), "charged scales lost hazard cue");
    }
    int first = Frame(6, 0, true);
    int last = Frame(6, 24, true);
    Check(first > last && last > 0 && Array.IndexOf(textures, Art("plume"), 0, last) < 0, "tail must fade before head");
    Check(Frame(6, 30, true) == 0, "lingering silhouette");
    Check(maxDraw <= 240, "dragon draw budget");
    Console.WriteLine($"Peak dragon sprites: {maxDraw}. Reveal, storm, wave and sparring passed.");
}
