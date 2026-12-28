using FracturedRefrain.Content.Buffs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class ClockworkPlane : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.StaffMinionSlotsRequired[Type] = 1;
        ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        ItemID.Sets.LockOnIgnoresCollision[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.DamageType = DamageClass.Summon;
        Item.damage = 12;
        Item.knockBack = 2f;
        Item.mana = 10;
        Item.useTime = Item.useAnimation = 30;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 10);
        Item.UseSound = SoundID.Item44;
        Item.buffType = ModContent.BuffType<ClockworkPlaneBuff>();
        Item.shoot = ModContent.ProjectileType<ClockworkPlaneMinion>();
        Item.shootSpeed = 1f;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer && player.altFunctionUse != 2)
        {
            player.AddBuff(Item.buffType, 2);
            int index = Projectile.NewProjectile(source, player.Top, Vector2.Zero, type, damage, knockback, player.whoAmI);
            if (index < Main.maxProjectiles)
                Main.projectile[index].originalDamage = Item.damage;
        }
        return false;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddRecipeGroup(RecipeGroupID.IronBar, 8)
        .AddRecipeGroup(RecipeGroupID.Wood, 15)
        .AddIngredient(ItemID.Cobweb, 20)
        .AddTile(TileID.Anvils)
        .Register();
}
