using FracturedRefrain.Content.Mounts.SteelShudder;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal abstract class Vehicle<T> : CityItem where T : ModMount
{
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 28;
        Item.useTime = Item.useAnimation = 18;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.value = Item.buyPrice(gold: this is SmartMechanicalArm ? 35 : 15);
        Item.rare = ItemRarityID.Yellow;
        Item.noMelee = true;
        Item.mountType = ModContent.MountType<T>();
    }
}
