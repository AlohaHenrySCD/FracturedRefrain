using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Harbor;

public sealed class TideCedarKeel : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 28;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.buyPrice(gold: 1);
        Item.rare = ItemRarityID.Blue;
        Item.material = true;
    }
}
