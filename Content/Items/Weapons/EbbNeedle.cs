using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class EbbNeedle : ModItem
{
    public override string LocalizationCategory => "EbbNeedle.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 54;
        Item.damage = 100;
        Item.knockBack = 3f;
        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = EbbNeedleThrust.Duration;
        Item.noUseGraphic = Item.noMelee = Item.channel = true;
        Item.shoot = ModContent.ProjectileType<EbbNeedleThrust>();
        Item.shootSpeed = 1f;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 3);
    }

    public override bool CanUseItem(Player player) => player.ownedProjectileCounts[Item.shoot] == 0;

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<WreckBrass>(8)
        .AddIngredient<MarineCrystal>(6)
        .AddRecipeGroup(Common.Systems.AetherglintSystem.SkyBars, 10)
        .AddTile(TileID.Anvils).Register();
}
