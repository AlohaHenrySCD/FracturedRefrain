using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Accessories;

public sealed class WindstrideBoots : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 28;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.buyPrice(gold: 4);
        Item.accessory = true;
    }

    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<AzureLoongPlayer>().windstride = true;
}
