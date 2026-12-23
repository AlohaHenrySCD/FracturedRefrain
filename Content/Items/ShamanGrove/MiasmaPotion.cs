using FracturedRefrain.Content.Buffs.ShamanGrove;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.ShamanGrove;

public sealed class MiasmaPotion : ModItem
{
    public override string LocalizationCategory => "ShamanGrove";

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 32;
        Item.useStyle = ItemUseStyleID.DrinkLiquid;
        Item.useTime = Item.useAnimation = 17;
        Item.UseSound = SoundID.Item3;
        Item.consumable = true;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.buyPrice(silver: 20);
        Item.buffType = ModContent.BuffType<MiasmaWard>();
        Item.buffTime = 5 * 60 * 60;
    }
}
