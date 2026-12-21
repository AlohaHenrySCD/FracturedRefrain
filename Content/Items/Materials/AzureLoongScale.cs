using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class AzureLoongScale : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 38;
        Item.height = 42;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(silver: 3);
        // TODO: 雷鳞甲配方（精金锭或钛金锭）。
    }
}
