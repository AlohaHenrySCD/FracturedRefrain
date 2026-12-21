using System.Collections.Generic;
using FracturedRefrain.Content.Items.Accessories;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class UndyingWyrmsBag : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = true;
        Item.ResearchUnlockCount = 3;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 36;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = Item.expert = true;
        Item.rare = ItemRarityID.Expert;
    }

    public override bool CanRightClick() => true;

    internal static IEnumerable<IItemDropRule> Rewards()
    {
        yield return ItemDropRule.Common(ModContent.ItemType<UndyingSoulShard>(), 1, 18, 26);
        yield return ItemDropRule.FewFromOptions(2, 1, ModContent.ItemType<CinderboneGreatsword>(),
            ModContent.ItemType<BlightboneBow>(), ModContent.ItemType<WeaveboneStaff>(),
            ModContent.ItemType<UndyingReliquaryStaff>());
        yield return ItemDropRule.Common(ModContent.ItemType<TriadSoulCore>(), 4);
    }

    public override void ModifyItemLoot(ItemLoot loot)
    {
        foreach (var rule in Rewards())
            loot.Add(rule);
        loot.Add(ItemDropRule.CoinsBasedOnNPCValue(ModContent.NPCType<CinderWyrm>()));
    }
}
