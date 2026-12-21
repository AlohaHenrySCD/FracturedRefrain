using FracturedRefrain.Content.Tiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Placeable;

public sealed class FirmamentShardBlock : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<FirmamentShardTile>());
        Item.width = Item.height = 28;
        Item.rare = ItemRarityID.LightPurple;
    }
}
