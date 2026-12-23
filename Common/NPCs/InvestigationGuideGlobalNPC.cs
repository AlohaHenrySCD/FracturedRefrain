using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public sealed class InvestigationGuideGlobalNPC : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == NPCID.Guide;

    public override void GetChat(NPC npc, ref string chat)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        InvestigationHint hint = InvestigationWorldSystem.GuideHint;
        if (hint != InvestigationHint.None && Main.rand.NextBool(4))
            chat = Language.GetTextValue($"Mods.FracturedRefrain.Investigation.Guide.{hint}");
    }
}
