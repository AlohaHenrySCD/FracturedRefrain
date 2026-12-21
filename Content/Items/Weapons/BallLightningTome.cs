using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class BallLightningTome : ModItem
{
    public override void SetDefaults()
    {
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
        Item.DefaultToMagicWeapon(ModContent.ProjectileType<BallLightningOrb>(), 36, 3f, true);
        Item.width = 48;
        Item.height = 52;
        Item.damage = 30;
        Item.knockBack = 2f;
        Item.mana = 14;
        Item.UseSound = SoundID.Item20;
    }
}
