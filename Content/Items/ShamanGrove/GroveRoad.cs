using FracturedRefrain.Content.Tiles.ShamanGrove;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.ShamanGrove;

public sealed class GroveRoad : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<GroveRoadTile>());
        Item.width = Item.height = 16;
        Item.value = Item.buyPrice(copper: 50);
    }
}
