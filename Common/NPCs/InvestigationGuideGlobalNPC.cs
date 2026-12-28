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

        Hardmode.Witnesses.ApplyGuideHint(ref chat);
        InvestigationHint hint = InvestigationWorldSystem.GuideHint;
        if (hint == InvestigationHint.None)
            return;

        string aside = Language.GetTextValue($"Mods.FracturedRefrain.Investigation.Guide.{hint}");
        chat = string.IsNullOrWhiteSpace(chat) ? aside : $"{chat} {aside}";
    }
}
