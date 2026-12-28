using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Systems;

internal static class LoongOwner
{
    // Keep every ID exactly representable in native float AI slots. Zero means not synced yet.
    private static int lastId;
    internal static int NextId() => lastId = lastId % 0xFFFFFF + 1;

    private static NPC Active(float slot)
    {
        if (!AzureLoongRules.ValidSlot(slot, Main.maxNPCs))
            return null;
        NPC npc = Main.npc[(int)slot];
        return npc is { active: true, life: > 0 } ? npc : null;
    }

    internal static AzureLoong Head(float slot, float encounter) =>
        encounter > 0 && Active(slot)?.ModNPC is AzureLoong { Fighting: true } head &&
        head.Encounter == encounter ? head : null;

    internal static LoongThunderNode Node(float slot, float identity, float encounter) =>
        identity != 0 && Active(slot)?.ModNPC is LoongThunderNode node &&
        node.NPC.ai[2] == identity && node.NPC.ai[3] == encounter && node.Anchored &&
        Head(node.NPC.ai[0], encounter) != null ? node : null;

    internal static void Retire(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        npc.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }
}
