using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.SkyOre;

public sealed class AetherglintOre : ModItem
{
    public override string LocalizationCategory => "SkyOre.Items";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<AetherglintOreTile>());
        Item.width = Item.height = 16;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(silver: 1);
    }
}
