// Minimal headless tML surface. The world hooks, damage gates, timers and packet handlers
// under test are linked from the mod. No game installation or NuGet packages required.
global using Vector2 = System.Numerics.Vector2;
using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria;
using Terraria.ID;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent.ItemDropRules;

namespace Microsoft.Xna.Framework { public struct Color; }
namespace Microsoft.Xna.Framework.Graphics { public class SpriteBatch; }
namespace Terraria.GameContent.ItemDropRules
{
    public class NPCLoot { public Type PersonalItem; public int Amount; }
}
namespace Terraria.ID
{
    public static class NPCID
    {
        public static class Sets
        {
            public static readonly bool[] NeedsExpertScaling = new bool[1003];
        }
        public const int MoonLordCore = 398, LunarTowerSolar = 517, LunarTowerVortex = 422,
            LunarTowerNebula = 507, LunarTowerStardust = 493;
    }
    public static class BuffID { public const int PotionSickness = 21; }
    public static class ItemID { public const int SuperHealingPotion = 3544; }
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class MessageID { public const int WorldData = 7, PlayerLifeMana = 16, PlayerBuffs = 50, MoonlordHorror = 103, SyncNPC = 23; }
    public static class MusicID { public const int Boss5 = 5; }
}
namespace Terraria.ModLoader.IO
{
    public class TagCompound : Dictionary<string, bool>
    {
        public bool GetBool(string key) => this.GetValueOrDefault(key);
    }
}
namespace Terraria.ModLoader
{
    public sealed class AutoloadBossHeadAttribute : Attribute { }

    public class ModSystem
    {
        public ModSystem Mod => this;
        public ModPacket GetPacket() => new();
        public virtual void Load() { }
        public virtual void ClearWorld() { }
        public virtual void SaveWorldData(TagCompound tag) { }
        public virtual void LoadWorldData(TagCompound tag) { }
        public virtual void NetSend(BinaryWriter writer) { }
        public virtual void NetReceive(BinaryReader reader) { }
        public virtual void PreUpdateTime() { }
    }
    public class GlobalNPC
    {
        public virtual bool AppliesToEntity(NPC entity, bool lateInstantiation) => true;
        public virtual void OnKill(NPC npc) { }
    }
    public class ModNPC
    {
        public NPC NPC = new();
        public int Type => NPC.type;
        public int Music;
        public virtual void SetStaticDefaults() { }
        public virtual void SetDefaults() { }
        public virtual void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) { }
        public virtual void ModifyNPCLoot(NPCLoot loot) { }
        public virtual void BossLoot(ref int potionType) { }
        public virtual bool CheckActive() => true;
        public virtual bool CheckDead() => true;
        public virtual bool CanHitPlayer(Player p, ref int slot) => true;
        public virtual bool CanHitNPC(NPC n) => true;
        public virtual void SendExtraAI(BinaryWriter writer) { }
        public virtual void ReceiveExtraAI(BinaryReader reader) { }
        public virtual void HitEffect(NPC.HitInfo hit) { }
        public virtual void OnKill() { }
        public virtual void AI() { }
        public virtual bool PreDraw(SpriteBatch batch, Vector2 pos, Color color) => true;
    }
    public static class ModContent
    {
        public static int NPCType<T>() => typeof(T) == typeof(CrimsonSeamTailor) ? 1001 : 1002;
        public static int ItemType<T>() => 1003;
        public static int ProjectileType<T>() => 1004;
        public static T GetInstance<T>() where T : new() => new();
    }
    public class ModPacket() : BinaryWriter(new MemoryStream())
    {
        public static readonly List<(int player, byte[] bytes)> Sent = [];
        public void Send(int id) => Sent.Add((id, ((MemoryStream)BaseStream).ToArray()));
    }
}
namespace Terraria
{
    public static class Main
    {
        public const int maxPlayers = 6, maxNPCs = 5, myPlayer = 0, spawnTileX = 20, spawnTileY = 30;
        public static int netMode = NetmodeID.Server;
        public static NPC[] npc = Enumerable.Range(0, maxNPCs).Select(i => new NPC()).ToArray();
        public static Player[] player = Enumerable.Range(0, maxPlayers).Select(i => new Player { whoAmI = i }).ToArray();
        public static Player LocalPlayer => player[0];
        public static IEnumerable<Player> ActivePlayers => player.Where(p => p.active);
        public static Projectile[] ActiveProjectiles = [];
    }
    public class Netplay
    {
        public static Netplay[] Clients = Main.player.Select(_ => new Netplay()).ToArray();
        public static Netplay Connection = new();
        public int State = 10;
        public bool PendingTermination;
    }
    public static class NetMessage
    {
        public static readonly List<int> Sent = [];
        public static void SendData(int type, int number = -1) => Sent.Add(type);
    }
    public class Item
    {
        public int type;
        public static int buyPrice(int gold) => gold;
    }
    public class Player
    {
        public int whoAmI, statLife = 13, statLifeMax2 = 500, potionDelay = 900, direction = 1;
        public bool active = true, dead, ghost, noItems, CCed, sick = true;
        public Item HeldItem = new();
        public Vector2 Center;
        public float Distance(Vector2 point) => Vector2.Distance(Center, point);
        public object GetSource_Misc(string s) => this;
        public void ClearBuff(int id) { if (id == BuffID.PotionSickness) sick = false; }
    }
    public class NPC
    {
        // Master mode spawn parameters, independent of the player slots used for targeting tests.
        public static int ScalingPlayers = 1;
        public record struct HitInfo(int Damage, bool InstantKill = false);
        public static int MoonLordCountdown, MaxMoonLordCountdown;
        public static bool downedMoonlord, LunarApocalypseIsUp;
        public static int MoonAttempts, Failures;
        public bool[] playerInteraction = new bool[Main.maxPlayers];
        public bool dontCountMe;
        public ModNPC ModNPC => Logic;
        public int whoAmI, type, width, height, life, lifeMax, damage, defense, defDamage, defDefense, target, aiStyle, npcSlots, value;
        public bool active, boss, noGravity, netAlways, lavaImmune, noTileCollide, dontTakeDamage, netUpdate;
        public float knockBackResist;
        public bool HasValidTarget => target < Main.maxPlayers && Main.player[target].active && !Main.player[target].dead;
        public Vector2 Center, velocity;
        public float[] ai = new float[4];
        public ModNPC Logic;
        public static bool AnyNPCs(int type) => Main.npc.Any(n => n.active && n.type == type);
        public static bool AnyDanger() => false;
        public static void SpawnOnPlayer(int player, int type)
        {
            MoonAttempts++;
            if (Failures > 0) { Failures--; return; }
            NewNPC(null, 0, 0, type, Target: player);
        }
        public static int NewNPC(object source, int x, int y, int type, float ai0 = 0, float ai1 = 0,
            float ai2 = 0, float ai3 = 0, int Target = 0)
        {
            int i = Array.FindIndex(Main.npc, n => !n.active);
            if (i < 0) return Main.maxNPCs;
            NPC n = Main.npc[i] = new NPC { whoAmI = i, type = type, active = true, target = Target,
                Center = new(x, y), ai = [ai0, ai1, ai2, ai3] };
            if (type == ModContent.NPCType<CrimsonSeamTailor>() || type == ModContent.NPCType<StarKnot>())
            {
                n.Logic = type == ModContent.NPCType<StarKnot>() ? new StarKnot() : new CrimsonSeamTailor();
                n.Logic.NPC = n;
                n.Logic.SetDefaults();
                // NPC.ScaleStats skips both difficulty and the mod hook for harmless targets
                // unless the type explicitly opts in. SetDefaults fills life after scaling.
                if (NPCID.Sets.NeedsExpertScaling[type] || (n.lifeMax > 5 && n.damage != 0))
                {
                    n.lifeMax *= 3;
                    n.damage *= 3;
                    n.Logic.ApplyDifficultyAndPlayerScaling(ScalingPlayers, ScalingPlayers == 2 ? 1.35f : 1f, 0.85f);
                }
                n.life = n.lifeMax;
                n.defDamage = n.damage;
                n.defDefense = n.defense;
            }
            return i;
        }
        public object GetSource_FromAI() => this;
        public Vector2 DirectionTo(Vector2 point) => (point - Center).SafeNormalize(Vector2.UnitX);
        public void checkDead()
        {
            if (life <= 0 && Logic.CheckDead()) { Logic.OnKill(); active = false; }
        }
    }
    public class Projectile
    {
        public object ModProjectile;
        public bool Killed;
        internal static readonly List<ThreadKind> Shots = [];
        public void Kill() => Killed = true;
        public static void NewProjectile(object source, Vector2 origin, Vector2 velocity, int type, int damage,
            int kb, int owner, int kind, int slot, int encounter) => Shots.Add((ThreadKind)kind);
    }
    public static class Extensions
    {
        public static Vector2 SafeNormalize(this Vector2 v, Vector2 fallback) => v == default ? fallback : Vector2.Normalize(v);
        public static Vector2 RotatedBy(this Vector2 v, double angle) => Vector2.Transform(v, System.Numerics.Matrix3x2.CreateRotation((float)angle));
        public static Vector2 ToRotationVector2(this float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
        public static void WriteVector2(this BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
        public static Vector2 ReadVector2(this BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
    }
}
namespace FracturedRefrain.Common.Systems
{
    public static class ShatteredFirmamentSystem { public static bool InMainWorld = true; }
}
namespace FracturedRefrain.Common.Net
{
    internal static class PacketHandler
    {
        internal static readonly Dictionary<PacketType, Action<BinaryReader, int, int>> Handlers = [];
        internal static void Register(PacketType type, Action<BinaryReader, int, int> action) => Handlers.Add(type, action);
        internal static void Request(PacketType type) { }
    }
}
namespace FracturedRefrain.Common.Hardmode
{
    internal static class WorkshopLoot
    {
        internal static void Personal<T>(NPCLoot loot, int amount = 1)
        {
            loot.PersonalItem = typeof(T);
            loot.Amount = amount;
        }
    }
}
namespace FracturedRefrain.Common.Hardmode.CrimsonTailor
{
    public class CrimsonShuttle;
    public class CrimsonThreadShard;
    public class TailorThread(CrimsonSeamTailor owner) { public bool BelongsTo(CrimsonSeamTailor boss) => owner == boss; }
    public static class TailorView
    {
        public static int RestoreFlashes { get; private set; }
        public static void ShowRestore() => RestoreFlashes++;
        public static void Update(CrimsonSeamTailor boss) { }
        public static void DrawKnot(SpriteBatch batch, Vector2 center) { }
        public static void DrawBoss(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 screen) { }
    }
}
