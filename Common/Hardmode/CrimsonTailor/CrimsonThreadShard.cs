using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed class CrimsonThreadShard : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 26;
        Item.height = 36;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Red;
    }
}
