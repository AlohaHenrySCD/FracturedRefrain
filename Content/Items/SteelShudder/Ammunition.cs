using FracturedRefrain.Content.Projectiles.SteelShudder;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal sealed class IndustrialBulletCore : CityItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.buyPrice(silver: 50);
        Item.rare = ItemRarityID.Yellow;
    }
}

internal sealed class HolyBullet() : CityBullet<HolyRound>(21, ItemID.PixieDust);
internal sealed class DarkBullet() : CityBullet<DarkRound>(23, ItemID.SoulofNight);
internal sealed class FireBullet() : CityBullet<FireRound>(22, ItemID.HellstoneBar);
internal sealed class WaterBullet() : CityBullet<WaterRound>(20, ItemID.BottledWater);
internal sealed class IceBullet() : CityBullet<IceRound>(21, ItemID.IceBlock);
internal sealed class LightningBullet() : CityBullet<LightningRound>(20, ItemID.Wire);
internal sealed class ExplosiveBullet() : CityBullet<ExplosiveRound>(22, ItemID.ExplosivePowder);
