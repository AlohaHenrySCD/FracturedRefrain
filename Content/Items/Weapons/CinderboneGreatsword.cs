using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class CinderboneGreatsword : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 80;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 235;
        Item.knockBack = 7;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 21;
        Item.autoReuse = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item1;
        Item.shoot = ModContent.ProjectileType<CinderFangSlash>();
        Item.shootSpeed = 19;
    }
}
