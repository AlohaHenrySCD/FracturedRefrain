using FracturedRefrain.Content.Buffs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class ThunderInfusionPotion : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 20;
        Item.height = 30;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.buyPrice(silver: 50);
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = true;
        Item.useStyle = ItemUseStyleID.DrinkLiquid;
        Item.useTime = Item.useAnimation = 17;
        Item.UseSound = SoundID.Item3;
        Item.buffType = ModContent.BuffType<ThunderInfusionBuff>();
        Item.buffTime = 8 * 60 * 60;
    }
}
