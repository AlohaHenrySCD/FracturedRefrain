using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Harbor;

public sealed class StarTideCanvas : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 30;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.buyPrice(gold: 2);
        Item.rare = ItemRarityID.Blue;
        Item.material = true;
    }
}
