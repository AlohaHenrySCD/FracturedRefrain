using System.Collections.Generic;
using FracturedRefrain.Content.Items.Accessories;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class AzureLoongBag : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = true;
        ItemID.Sets.PreHardmodeLikeBossBag[Type] = true;
        Item.ResearchUnlockCount = 3;
    }

    public override void SetDefaults()
    {
        Item.width = 46;
        Item.height = 48;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = Item.expert = true;
        Item.rare = ItemRarityID.Expert;
    }

    public override bool CanRightClick() => true;

    internal static IEnumerable<IItemDropRule> Rewards()
    {
        yield return ItemDropRule.FewFromOptions(2, 1, ModContent.ItemType<LoongScaleWhip>(),
            ModContent.ItemType<ThunderboltBlade>(), ModContent.ItemType<BallLightningRifle>(),
            ModContent.ItemType<BallLightningTome>());
        yield return ItemDropRule.Common(ModContent.ItemType<AzureLoongScale>(), 1, 16, 24);
        yield return ItemDropRule.Common(ModContent.ItemType<ThunderThorns>(), 5);
    }

    public override void ModifyItemLoot(ItemLoot itemLoot)
    {
        foreach (var rule in Rewards())
            itemLoot.Add(rule);
        itemLoot.Add(ItemDropRule.CoinsBasedOnNPCValue(ModContent.NPCType<AzureLoong>()));
    }
}
