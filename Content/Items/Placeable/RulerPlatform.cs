using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class RulerPlatform : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<RulerPlatformTile>());
        Item.width = 32;
        Item.height = 12;
        Item.value = Item.buyPrice(copper: 10);
    }
}
