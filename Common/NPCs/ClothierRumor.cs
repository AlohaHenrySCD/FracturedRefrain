using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public sealed class ClothierRumor : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == NPCID.Clothier;

    public override void GetChat(NPC npc, ref string chat)
    {
        if (Main.netMode == NetmodeID.Server || !NPC.downedBoss3 ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;
        string memory = Language.GetTextValue("Mods.FracturedRefrain.PrehardmodeRumors.Clothier");
        chat = string.IsNullOrWhiteSpace(chat) ? memory : $"{chat} {memory}";
    }
}
