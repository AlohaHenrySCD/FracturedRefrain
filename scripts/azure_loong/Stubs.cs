// Offline engine boundary for the real clue store and owner lookups.
namespace Terraria
{
    internal static class Main
    {
        internal const int maxNPCs = 200;
        internal static readonly NPC[] npc = new NPC[maxNPCs];
        internal static int netMode;
        internal static bool hardMode { get; set; }
        internal static IEnumerable<NPC> ActiveNPCs => npc.Where(n => n?.active == true);
        internal static void NewText(string text, int color) { }
        internal static class BestiaryTracker
        {
            internal static class Kills { internal static void RegisterKill(NPC npc) { } }
        }
    }

    internal class Player
    {
        internal bool active = true;
        internal bool dead { get; set; }
        internal bool ghost { get; set; }
        internal int whoAmI { get; init; }
        internal Microsoft.Xna.Framework.Vector2 Center { get; set; }
        internal bool WithinRange(Microsoft.Xna.Framework.Vector2 point, int range) =>
            Math.Abs(point.X - Center.X) <= range;
    }

    internal class NPC
    {
        internal static bool downedMoonlord, downedBoss2;
        internal Microsoft.Xna.Framework.Vector2 Center { get; set; }
        internal bool boss, friendly, dontTakeDamage;
        internal int Kills;
        internal void StrikeInstantKill() => Kills++;
        internal void PlayerInteraction(int id) { }
        internal object GetSource_FromAI() => null;
        internal static bool AnyNPCs(int type) => throw new NotSupportedException();
        internal static int NewNPC(object source, int x, int y, int type, int Target) => throw new NotSupportedException();
        internal bool active = true;
        internal int life = 1;
        internal int whoAmI { get; init; }
        internal object ModNPC;
        internal float[] ai = new float[4];
    }

    internal static class NetMessage
    {
        internal static int Broadcasts;
        internal static void SendData(int id, int number = 0) => Broadcasts++;
    }
}

namespace Terraria.ID
{
    internal static class MessageID { internal const int WorldData = 7, SyncNPC = 23; }
    internal static class NetmodeID { internal const int MultiplayerClient = 1, Server = 2; }
}

namespace Terraria.ModLoader.IO
{
    public class TagCompound : Dictionary<string, int>
    {
        public byte GetByte(string key) => (byte)GetInt(key);
        public int GetInt(string key) => this.GetValueOrDefault(key);
    }
}

namespace Terraria.ModLoader
{
    internal static class ModContent { internal static int NPCType<T>() => 1; }
    public abstract class ModSystem
    {
        public abstract void ClearWorld();
        public abstract void SaveWorldData(IO.TagCompound tag);
        public abstract void LoadWorldData(IO.TagCompound tag);
        public abstract void NetSend(BinaryWriter writer);
        public abstract void NetReceive(BinaryReader reader);
    }
}

namespace FracturedRefrain.Common.Systems
{
    internal static class ShatteredFirmamentSystem { internal static bool InMainWorld = true; }
}

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong
{
    internal class AzureLoong
    {
        internal bool Fighting = true, Landed;
        internal bool Defeated => !Fighting;
        internal int Encounter, TownSpawns;
        internal Terraria.NPC NPC;
        internal void BecomeTownNPC() => TownSpawns++;
        internal void BeginSpar() => throw new NotSupportedException();
    }
    internal class LoongThunderNode { internal Terraria.NPC NPC; internal bool Anchored = true; }
}

namespace Microsoft.Xna.Framework
{
    internal static class Color { internal const int Aquamarine = 0; }
    internal record struct Vector2(float X, float Y)
    {
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.X - b.X, a.Y - b.Y);
    }
}
namespace Terraria.Chat
{
    internal static class ChatHelper { internal static void BroadcastChatMessage(string text, int color) { } }
}
namespace Terraria.Localization
{
    internal static class Language { internal static string GetTextValue(string key) => key; }
    internal static class NetworkText { internal static string FromKey(string key) => key; }
}
namespace FracturedRefrain.Content.NPCs.Town
{
    internal class AzureLoongTownNPC { }
}
