using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode;

internal static class WorkshopLoot
{
    // Vanilla DropPerPlayerOnThePlayer clears the source NPC's coin value. Preserve
    // the existing book reward and include players who only hit its sketches.
    internal static void Personal<T>(NPCLoot loot, int amount = 1) where T : ModItem =>
        loot.Add(new ParticipationDrop(ModContent.ItemType<T>(), amount));

    private sealed class ParticipationDrop(int type, int count) : DropPerPlayerOnThePlayer(type, 1, count, count, null)
    {
        public override ItemDropAttemptResult TryDroppingItem(DropAttemptInfo info)
        {
            NPC npc = info.npc;
            if (npc.ModNPC is BlankNotebookBoss && Main.netMode == NetmodeID.Server)
                foreach (Player player in Main.ActivePlayers)
                    if (GrandLibraryWorldSystem.VaultBounds.Contains(player.Center.ToTileCoordinates()))
                        npc.playerInteraction[player.whoAmI] = true;
            float value = npc.value;
            try { return base.TryDroppingItem(info); }
            finally { npc.value = value; }
        }
    }
}

public sealed class SupplyDrops : GlobalNPC
{
    private sealed class Gate(Condition requirement) : IItemDropRuleCondition
    {
        public bool CanDrop(DropAttemptInfo info) => !info.npc.SpawnedFromStatue && requirement.IsMet();
        public bool CanShowItemDropInUI() => true;
        public string GetConditionDescription() => requirement.Description.Value;
    }

    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        void Supply<T>(Condition condition, int chance = 1, int min = 1, int max = 1) where T : ModItem =>
            npcLoot.Add(ItemDropRule.ByCondition(new Gate(condition), ModContent.ItemType<T>(), chance, min, max));

        if (npc.ModNPC is BlankNotebookBoss)
        {
            WorkshopLoot.Personal<OriginalInk>(npcLoot);
            WorkshopLoot.Personal<LooseCover>(npcLoot);
        }

        switch (npc.type)
        {
            case NPCID.Shark:
                Supply<WreckBrass>(Condition.Hardmode, 1, 2, 3);
                break;
            case NPCID.Squid or NPCID.PinkJellyfish:
                Supply<MarineCrystal>(Condition.Hardmode, 1, 2, 3);
                break;
            case NPCID.GiantTortoise or NPCID.Arapaima:
                Supply<SymbioticSpore>(Condition.DownedMechBossAll, 1, 2, 3);
                break;
            case NPCID.MossHornet:
                Supply<AncientPollen>(Condition.DownedMechBossAll, 1, 2, 3);
                break;
            case NPCID.Lihzahrd or NPCID.LihzahrdCrawler or NPCID.FlyingSnake:
                Supply<SunPrism>(Condition.DownedPlantera, 1, 1, 2);
                break;
            case NPCID.FireImp or NPCID.Hellbat or NPCID.LavaSlime or NPCID.Demon or NPCID.VoodooDemon or NPCID.BoneSerpentHead:
                Supply<EmberAsh>(Condition.Hardmode, 1, 1, 2);
                break;
            case NPCID.Lavabat:
                Supply<LivingMagma>(Condition.DownedMechBossAny, 1, 1, 2);
                Supply<EmberAsh>(Condition.Hardmode);
                break;
            case NPCID.RedDevil:
                Supply<DemonIchor>(Condition.DownedMechBossAny, 1, 2, 4);
                Supply<EmberAsh>(Condition.Hardmode);
                break;
            case NPCID.Mothron:
                Supply<FilmScrap>(Condition.DownedPlantera, 1, 4, 6);
                break;
            case NPCID.Butcher or NPCID.Psycho or NPCID.SwampThing or NPCID.Frankenstein or NPCID.Reaper:
                Supply<FilmScrap>(Condition.DownedPlantera, 3);
                break;
            case NPCID.Pumpking or NPCID.MourningWood:
                Supply<HarvestWax>(Condition.DownedPlantera, 1, 3, 5);
                break;
            case >= NPCID.Scarecrow1 and <= NPCID.Scarecrow10:
            case NPCID.Hellhound or NPCID.Splinterling:
                Supply<HarvestWax>(Condition.DownedPlantera, 3);
                break;
            case NPCID.IceQueen or NPCID.Everscream or NPCID.SantaNK1:
                Supply<FrostGear>(Condition.DownedPlantera, 1, 3, 5);
                break;
            case NPCID.ElfArcher or NPCID.ZombieElf or NPCID.ZombieElfBeard or NPCID.ZombieElfGirl
                or NPCID.Nutcracker or NPCID.NutcrackerSpinning or NPCID.Flocko or NPCID.GingerbreadMan:
                Supply<FrostGear>(Condition.DownedPlantera, 3);
                break;
        }
    }
}

public sealed class FurnaceCrates : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        if (item.type == ItemID.OceanCrateHard)
        {
            itemLoot.Add(ItemDropRule.Common(ModContent.ItemType<WreckBrass>(), 1, 2, 4));
            itemLoot.Add(ItemDropRule.Common(ModContent.ItemType<MarineCrystal>(), 1, 2, 4));
        }
        if (item.type == ItemID.LavaCrateHard)
            itemLoot.Add(ItemDropRule.ByCondition(new Conditions.BeatAnyMechBoss(),
                ModContent.ItemType<LivingMagma>(), 1, 3, 5));
    }
}
