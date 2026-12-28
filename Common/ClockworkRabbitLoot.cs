using System.Collections.Generic;
using FracturedRefrain.Content.Items.Armor;
using FracturedRefrain.Content.Items.Accessories;
using FracturedRefrain.Content.Items.Consumables;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.Items.Vanity;
using FracturedRefrain.Content.Items.Weapons;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

internal static class ClockworkRabbitLoot
{
    internal static void Register(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<ClockworkRabbitBag>()));
        var classic = new LeadingConditionRule(new Conditions.NotExpert());
        foreach (var reward in Rewards())
            classic.OnSuccess(reward);
        npcLoot.Add(classic);
    }

    internal static IEnumerable<IItemDropRule> Rewards()
    {
        yield return ItemDropRule.FewFromOptions(2, 1, ModContent.ItemType<MarbleSoda>(),
            ModContent.ItemType<HourRapier>(), ModContent.ItemType<PocketOrrery>(), ModContent.ItemType<GuardBell>());
        yield return ItemDropRule.Common(ModContent.ItemType<ClockworkBrass>(), 1, 18, 22);
        yield return ItemDropRule.Common(ModContent.ItemType<ClockworkRabbitEars>());
        yield return ItemDropRule.Common(ModContent.ItemType<RabbitWindingKey>());
        yield return ItemDropRule.Common(ModContent.ItemType<StoppedPocketWatch>());
        yield return ItemDropRule.Common(ModContent.ItemType<RabbitCufflink>());
    }
}
