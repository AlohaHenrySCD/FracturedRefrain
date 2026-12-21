using FracturedRefrain.Content.Items.Materials;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class LibraryPaperBundle : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 3;

    public override void SetDefaults()
    {
        Item.width = 40;
        Item.height = 36;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Yellow;
        Item.consumable = true;
    }

    public override bool CanRightClick() => true;

    public override void ModifyItemLoot(ItemLoot loot)
    {
        loot.Add(ItemDropRule.Common(ModContent.ItemType<ChewedPage>(), 1, 18, 24));
        loot.Add(ItemDropRule.Common(ModContent.ItemType<OrigamiCardstock>(), 1, 12, 16));
        loot.Add(ItemDropRule.Common(ModContent.ItemType<ForbiddenGraphiteCore>(), 1, 6, 8));
    }
}
