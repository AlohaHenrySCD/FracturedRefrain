using FracturedRefrain.Content.Tiles.SteelShudder;
using FracturedRefrain.Content.Walls.SteelShudder;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal abstract class Fixture<T> : CityItem where T : ModTile
{
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<T>());
        Item.width = Item.height = 32;
        Item.value = typeof(CityBlock).IsAssignableFrom(typeof(T)) ? 40 : Item.buyPrice(silver: 25);
    }
}

internal abstract class Panel<T> : CityItem where T : ModWall
{
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableWall(ModContent.WallType<T>());
        Item.width = Item.height = 32;
        Item.value = 10;
    }
}
