using FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class ClockworkRabbitBag : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = true;
        ItemID.Sets.PreHardmodeLikeBossBag[Type] = true;
        Item.ResearchUnlockCount = 3;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 40;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = Item.expert = true;
        Item.rare = ItemRarityID.Expert;
    }

    public override bool CanRightClick() => true;

    public override void ModifyItemLoot(ItemLoot itemLoot)
    {
        foreach (var reward in ClockworkRabbitLoot.Rewards())
            itemLoot.Add(reward);
        itemLoot.Add(ItemDropRule.CoinsBasedOnNPCValue(ModContent.NPCType<ClockworkRabbitBoss>()));
    }
}
