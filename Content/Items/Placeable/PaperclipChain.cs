using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class PaperclipChain : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<PaperclipChainTile>());
        Item.width = 16;
        Item.height = 28;
        Item.value = Item.buyPrice(copper: 10);
    }
}
