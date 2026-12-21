using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class ForbiddenGraphiteCore : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    public override void SetDefaults()
    {
        Item.width = Item.height = 22;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Yellow;
        Item.value = Item.sellPrice(silver: 20);
    }
}
