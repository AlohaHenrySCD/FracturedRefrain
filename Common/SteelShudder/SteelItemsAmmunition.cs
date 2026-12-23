using FracturedRefrain.Content.Projectiles.SteelShudder;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal abstract class CityItem : ModItem
{
    public override string LocalizationCategory => "SteelShudder";
}

internal abstract class CityAmmo(int material) : CityItem
{
    internal (int Count, int Base, int Cores, int Material, int Station) RecipeSpec =>
        (100, ItemID.MusketBall, 1, material, TileID.HeavyWorkBench);

    public override void AddRecipes()
    {
        var spec = RecipeSpec;
        CreateRecipe(spec.Count).AddIngredient(spec.Base, spec.Count)
            .AddIngredient<IndustrialBulletCore>(spec.Cores).AddIngredient(spec.Material).AddTile(spec.Station).Register();
    }
}

internal abstract class CityBullet<T>(int damage, int material) : CityAmmo(material) where T : SteelRound
{
    public override void SetDefaults()
    {
        Item.width = 12;
        Item.height = 26;
        Item.damage = damage;
        Item.DamageType = DamageClass.Ranged;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = true;
        Item.knockBack = 2;
        Item.value = Item.buyPrice(silver: 1);
        Item.rare = ItemRarityID.Red;
        Item.shoot = ModContent.ProjectileType<T>();
        Item.shootSpeed = 5;
        Item.ammo = AmmoID.Bullet;
    }
}
