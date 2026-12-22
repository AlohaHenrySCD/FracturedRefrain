using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance;

internal static class VanillaBalanceSystem
{
    // Calamity already owns these adjustments when both mods are loaded.
    internal static bool Enabled => !ModLoader.HasMod("CalamityMod");

    internal static bool BossAlive()
    {
        // AnyDanger also counts invasions and lunar pillars. Include individual Eater segments instead.
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss || npc.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
                return true;
        return false;
    }
}
