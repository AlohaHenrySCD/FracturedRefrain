using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class TidalCompass : ModItem
{
    public override string LocalizationCategory => "SeekingMagic.Items";

    public override void SetDefaults()
    {
        Item.DefaultToMagicWeapon(ModContent.ProjectileType<TidalMeteor>(), 16, 13f, true);
        Item.width = 40;
        Item.height = 52;
        Item.damage = 200;
        Item.mana = 7;
        Item.knockBack = 3f;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 3);
        Item.UseSound = SoundID.Item21;
    }

    public override Vector2? HoldoutOffset() => new(-16, -16);

    public override void AddRecipes() => CreateRecipe()
        .AddRecipeGroup(Common.Systems.AetherglintSystem.SkyBars, 10)
        .AddIngredient(ItemID.SoulofFlight, 16)
        .AddIngredient(ItemID.SunplateBlock, 10).AddIngredient<MarineCrystal>(6)
        .AddTile(TileID.MythrilAnvil).Register();
}

public sealed class SporeChimes : ModItem
{
    public override string LocalizationCategory => "SeekingMagic.Items";

    public override void SetDefaults()
    {
        Item.DefaultToMagicWeapon(ModContent.ProjectileType<ChimeSpore>(), 24, 10f, true);
        Item.width = 52;
        Item.height = 48;
        Item.damage = 104;
        Item.mana = 12;
        Item.knockBack = 2f;
        Item.rare = ItemRarityID.Lime;
        Item.value = Item.sellPrice(gold: 5);
        Item.UseSound = SoundID.Item9;
    }

    public override Vector2? HoldoutOffset() => new(-12, 12);

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
            ChimeSpore.Fire(player, source, position, velocity, type, damage, knockback);
        return false;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<AncientPollen>(12).AddIngredient<SymbioticSpore>(8)
        .AddTile(TileID.MythrilAnvil).Register();
}

public sealed class SunseekerNegative : ModItem
{
    public override string LocalizationCategory => "SeekingMagic.Items";

    public override void SetDefaults()
    {
        Item.DefaultToMagicWeapon(ModContent.ProjectileType<SunseekerStar>(), 22, 19f, true);
        Item.width = 52;
        Item.height = 50;
        Item.damage = 280;
        Item.mana = 13;
        Item.knockBack = 4f;
        Item.rare = ItemRarityID.Yellow;
        Item.value = Item.sellPrice(gold: 7);
        Item.UseSound = SoundID.Item43;
    }

    public override Vector2? HoldoutOffset() => new(-10, -4);

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<FilmScrap>(8).AddIngredient<SunPrism>(6)
        .AddTile(TileID.MythrilAnvil).Register();
}
