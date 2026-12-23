using FracturedRefrain.Content.Items.Materials;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Items;

public sealed class DreamRemnantBagLoot : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        if (item.type == ItemID.MoonLordBossBag)
            itemLoot.Add(ItemDropRule.Common(ModContent.ItemType<DreamRemnant>()));
    }
}
