using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal abstract class CityFood(bool drink = false) : CityItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.buyPrice(silver: this is MidnightChowFun ? 45 : 8);
        Item.consumable = true;
        Item.useTime = Item.useAnimation = 17;
        Item.useStyle = drink ? ItemUseStyleID.DrinkLiquid : ItemUseStyleID.EatFood;
        Item.UseSound = drink ? SoundID.Item3 : SoundID.Item2;
        Item.buffType = Item.buffTime = Item.healLife = Item.healMana = 0;
        if (this is MidnightChowFun)
        {
            Item.buffType = BuffID.WellFed3;
            Item.buffTime = 14400;
        }
    }
    public override bool? UseItem(Player player) => true;
}

internal abstract class StreetWear : CityItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 26;
        Item.vanity = true;
        Item.value = Item.buyPrice(gold: 1);
        Item.rare = ItemRarityID.Blue;
    }
}
