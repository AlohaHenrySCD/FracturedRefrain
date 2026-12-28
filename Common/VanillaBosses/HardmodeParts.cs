using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

// No extra AI for stat-only bosses or secondary HP pools.
public sealed class HardmodeParts : GlobalNPC
{
    private static int Life(int type) => type switch
    {
        NPCID.Deerclops => BossRules.DeerclopsLife,
        NPCID.QueenSlimeBoss => BossRules.QueenLife,
        NPCID.DD2Betsy => BossRules.BetsyLife,
        NPCID.MartianSaucerCore => BossRules.SaucerCoreLife,
        NPCID.MartianSaucerTurret => BossRules.TurretLife,
        NPCID.MartianSaucerCannon => BossRules.CannonLife,
        NPCID.DukeFishron => BossRules.DukeLife,
        NPCID.HallowBoss => BossRules.EmpressLife,
        NPCID.GolemHead => BossRules.GolemHeadLife,
        NPCID.GolemFistLeft or NPCID.GolemFistRight => BossRules.FistLife,
        NPCID.MoonLordHead => BossRules.MoonHeadLife,
        NPCID.MoonLordHand => BossRules.HandLife,
        _ => 0
    };

    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        Life(npc.type) > 0 && VanillaBossSystem.IsEnabled;

    public override void SetDefaults(NPC npc) => npc.lifeMax = Life(npc.type);
}
