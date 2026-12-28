using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

// A distant boss may not have an NPC slot on every client. Either side can
// put the knot to sleep, and both must be clear before movement resumes.
public sealed class StarKnotBossSystem : ModSystem
{
    private static bool serverBoss;
    private readonly bool[] ready = new bool[Main.maxPlayers];

    internal static bool Blocked => Main.netMode == NetmodeID.MultiplayerClient && serverBoss || BossPresent();

    internal static bool BossPresent()
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] ||
                npc.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail
                    or NPCID.TheDestroyer or NPCID.TheDestroyerBody or NPCID.TheDestroyerTail)
                return true;
        return false;
    }

    public override void Load() => PacketHandler.Register(PacketType.StarKnotBossState, Receive);

    public override void ClearWorld()
    {
        serverBoss = false;
        System.Array.Clear(ready);
    }

    public override void NetSend(BinaryWriter writer) => writer.Write(BossPresent());
    public override void NetReceive(BinaryReader reader) => ReadState(reader);

    private static void ReadState(BinaryReader reader)
    {
        byte value = reader.ReadByte();
        if (value <= 1)
            serverBoss = value == 1;
    }

    private static void Receive(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && size == 2)
            ReadState(reader);
    }

    private void SendState(int recipient = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)PacketType.StarKnotBossState);
        packet.Write(serverBoss);
        packet.Send(recipient);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            bool active = BossPresent();
            bool changed = serverBoss != active;
            if (changed)
            {
                serverBoss = active;
                SendState();
            }

            // WorldData precedes admission. A joiner can miss any number of
            // broadcasts in between, including the last boss leaving.
            for (int i = 0; i < ready.Length; i++)
            {
                bool admitted = Netplay.Clients[i] is { State: 10, PendingTermination: false };
                if (admitted && !ready[i] && (!changed || !NetMessage.buffer[i].broadcast))
                    SendState(i);
                ready[i] = admitted;
            }
            if (!changed)
                return;
        }
        if (Blocked)
            foreach (Player player in Main.ActivePlayers)
                player.GetModPlayer<InertiaStarKnotPlayer>().Sleep();
    }
}
