using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class SketchLamp : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SketchLampTile>());
        Item.width = 20;
        Item.height = 30;
        Item.value = Item.buyPrice(copper: 100);
    }
}
