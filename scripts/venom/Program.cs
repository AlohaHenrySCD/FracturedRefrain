using System.Numerics;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
}

static byte[] Serialize(Action<BinaryWriter> send)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    send(writer);
    return stream.ToArray();
}

static byte[] SpawnNpc()
{
    Main.netMode = NetmodeID.Server;
    var npc = new NPC();
    npc.venom.SetDefaults(npc);
    byte[] packet = Serialize(w => npc.venom.SendExtraAI(npc, null, w));
    Check(packet.Length == 4 && npc.venom.Life != 0, "NPC identity");
    npc.venom.ReceiveExtraAI(npc, null, new BinaryReader(new MemoryStream(new byte[4])));
    Check(npc.venom.Life == BitConverter.ToUInt32(packet), "server ignores client identity");
    Main.netMode = NetmodeID.MultiplayerClient;
    return packet;
}

static void SyncNpc(byte[] packet)
{
    NPC n = Main.slot;
    n.venom.ReceiveExtraAI(n, null, new BinaryReader(new MemoryStream(packet)));
}

static AncientBee Receive(byte[] packet, int stacks)
{
    // SyncProjectile constructs a fresh object without OnSpawn if the old one died.
    var mark = new AncientBee();
    mark.Projectile.ai = [0, stacks, 9];
    mark.ReceiveExtraAI(new BinaryReader(new MemoryStream(packet)));
    mark.AI();
    return mark;
}

static void Damage(int stacks, string name)
{
    var n = Main.slot;
    var hit = new NPC.HitModifiers();
    int damage = n.lifeRegen = 0;
    n.venom.ModifyIncomingHit(n, ref hit);
    n.venom.UpdateLifeRegen(n, ref damage);
    Check(hit.ArmorPenetration == stacks * 2 && n.lifeRegen == -20 * stacks && damage == 2 * stacks, name);
}

var a = SpawnNpc();
var b = SpawnNpc();
var shot = new AncientBee();
Check(Serialize(shot.SendExtraAI).Length == 1, "unmarked shot");
void Hit() => shot.OnHitNPC(Main.slot, default, 1);
Hit();
Check(!Main.ActiveProjectiles.Any(), "unknown NPC cannot receive poison");
SyncNpc(a);
Hit();
var old = Main.ActiveProjectiles.Single().ModProjectile;
var first = Serialize(old.SendExtraAI);
Check(first.Length == 5 && first[0] == 180 && first[1..].SequenceEqual(a), "wire order");
for (int i = 0; i < 6; i++) Hit();
Check(old.Projectile.ai[1] == 5 && old.Projectile.netUpdate, "stack cap");
old.Projectile.timeLeft = 121;
old.Projectile.netUpdate = false;
Hit();
Check(old.Projectile.timeLeft == 121 && !old.Projectile.netUpdate, "full mark cannot refresh early");
old.Projectile.timeLeft = 120;
Hit();
Check(old.Projectile.timeLeft == 180 && old.Projectile.netUpdate && old.Projectile.ai[1] == 5, "full mark refresh");
old.Projectile.timeLeft = 103;
var refresh = Serialize(old.SendExtraAI);
old.AI();
SyncNpc(a);
Damage(5, "unchanged NPC retains poison");
SyncNpc(b); // Same NPC object, same type, no SetDefaults.
Damage(0, "clear immediately on replacement");
SyncNpc(a);
Check(Main.slot.venom.Life == BitConverter.ToUInt32(b), "stale NPC snapshot cannot restore old identity");
Hit();
Check(!old.Projectile.active && Main.ActiveProjectiles.Single().ai[1] == 1, "replace before next AI");
Check(!Receive(first, 1).Projectile.active, "late first mark");
Check(!Receive(refresh, 5).Projectile.active, "late refresh after removal");
Check(!Receive(new byte[] { 180, 0, 0, 0, 0 }, 5).Projectile.active, "zero identity");
Damage(0, "no inherited damage");
var fresh = Main.ActiveProjectiles.Single().ModProjectile;
fresh.AI();
Damage(1, "new target starts fresh");

Main.slot = new NPC();
Check(!Receive(first, 1).Projectile.active, "missing NPC identity");
SyncNpc(a);
var joined = Receive(refresh, 5);
Check(joined.Projectile.netImportant && joined.Projectile.timeLeft == 103, "late join timer");
var weak = Receive(first, 2);
weak.Projectile.owner = 1;
weak.AI();
Damage(5, "highest mark wins");
Main.GameUpdateCount++;
weak.AI();
Damage(2, "stronger mark expired");
Main.GameUpdateCount += 2;
Main.slot.venom.ResetEffects(Main.slot);
Damage(0, "all marks expired");
joined.AI();
weak.AI();
Main.GameUpdateCount++;
joined.AI();
Damage(5, "weaker mark expired first");
Main.GameUpdateCount += 2;
Main.slot.venom.ResetEffects(Main.slot);
Damage(0, "stronger mark expired last");
Main.slot.type++;
Main.slot.venom = new AncientVenom();
SyncNpc(SpawnNpc());
joined.AI();
Check(!joined.Projectile.active, "transform");
Console.WriteLine("PASS venom identity, delayed packets, stacking, late join and expiry");

// Minimal tML surface for the two production classes compiled by test_exploration.py.
public static class Main
{
    public static int netMode;
    public static ulong GameUpdateCount;
    public static NPC slot = new();
    public static List<Projectile> shots = new();
    public static IEnumerable<Projectile> ActiveProjectiles => shots.Where(p => p.active);
}
public class NPC
{
    public AncientVenom venom = new();
    public int whoAmI, lifeRegen, type = 9;
    public bool friendly, CountsAsACritter;
    public Vector2 Center;
    public T GetGlobalNPC<T>() => (T)(object)venom;
    public struct HitInfo { }
    public struct HitModifiers { public int ArmorPenetration; }
}
public class Projectile
{
    public AncientBee ModProjectile;
    public int owner, type, timeLeft, penetrate, ArmorPenetration;
    public bool netUpdate, netImportant, active = true;
    public float[] ai = new float[3];
    public float scale;
    public Vector2 Center, velocity;
    public void Kill() => active = false;
}
public class ArsenalShot
{
    public Projectile Projectile = new();
    protected int Type => 0;
    protected bool Mine => true;
    protected NPC Target(int slot) => slot == 0 ? Main.slot : null;
    protected void Spawn<T>(Vector2 pos, Vector2 velocity, float factor, float a, float b, float c)
    {
        var bee = new AncientBee();
        bee.Projectile.ModProjectile = bee;
        bee.Projectile.ai = [a, b, c];
        bee.OnSpawn(null);
        Main.shots.Add(bee.Projectile);
    }
    protected void Setup(int school, int size, int time) { }
    protected bool DrawSideView(Color color, float x) => true;
    protected void Face(int dust) { }
}
public class GlobalNPC { }
public class BitReader { }
public class BitWriter { }
public class IEntitySource { }
public enum Color { Gold }
public static class DustID { public const int GoldFlame = 1; }
public static class DamageClass { public const int Summon = 1; }
public static class NetmodeID { public const int Server = 2, MultiplayerClient = 1; }
public static class ProjectileID
{
    public static class Sets { public static bool[] MinionShot = new bool[1]; }
    public static Vector2 SafeNormalize(this Vector2 v, Vector2 fallback) => fallback;
}
