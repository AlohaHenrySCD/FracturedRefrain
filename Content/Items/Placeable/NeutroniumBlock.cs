using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class NeutroniumBlock : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<NeutroniumTile>());
        Item.width = Item.height = 16;
        Item.maxStack = Item.CommonMaxStack;
    }
}
