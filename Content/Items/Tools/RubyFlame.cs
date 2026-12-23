using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class RubyFlame : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.LightRed;
    }

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Item.Center, .48f, .08f, .12f);
    }
}
