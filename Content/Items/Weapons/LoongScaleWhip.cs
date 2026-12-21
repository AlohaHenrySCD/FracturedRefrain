using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class LoongScaleWhip : ModItem
{
    public override void SetDefaults()
    {
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
        Item.DefaultToWhip(ModContent.ProjectileType<LoongScaleWhipProj>(), 32, 2f, 5f);
        Item.width = 60;
        Item.height = 58;
    }

    public override bool MeleePrefix() => true;
}
