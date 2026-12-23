using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.ShamanGrove;

public sealed class EmeraldLeaf : ModItem
{
    public override string LocalizationCategory => "ShamanGrove";

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Lime;
        Item.consumable = Item.material = false;
    }

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Item.Center, .06f, .36f, .19f);
    }
}
