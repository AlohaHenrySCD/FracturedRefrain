using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class NotebookBindingBlock : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<NotebookBindingTile>());
        Item.width = 24;
        Item.height = 24;
        Item.value = Item.buyPrice(copper: 20);
    }
}
