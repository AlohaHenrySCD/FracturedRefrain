using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public sealed class ClothierRumor : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == NPCID.Clothier;
    public override bool InstancePerEntity => true;

    // A dismantled dungeon may no longer supply keys. Each visitor can still
    // hear the tailor's story even if somebody else has already heard the bell.
    private bool told;

    public override void GetChat(NPC npc, ref string chat)
    {
        if (told || Main.netMode == NetmodeID.Server || !NPC.downedBoss3 ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;
        told = true;
        string memory = Language.GetTextValue("Mods.FracturedRefrain.PrehardmodeRumors.Clothier");
        chat = string.IsNullOrWhiteSpace(chat) ? memory : $"{chat} {memory}";
    }
}
