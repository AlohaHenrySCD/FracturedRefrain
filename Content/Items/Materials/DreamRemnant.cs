using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Materials;

public sealed class DreamRemnant : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Red;
    }
}
