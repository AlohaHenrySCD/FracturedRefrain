using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class TruantChalk : ModItem
{
    internal const int ShotInterval = 22;

    public override void SetStaticDefaults()
    {
        Item.staff[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 13;
        Item.knockBack = 2f;
        Item.mana = 5;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = ShotInterval;
        Item.useLimitPerAnimation = 1;
        Item.autoReuse = true;
        Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<ChalkStroke>();
        Item.shootSpeed = 1f;
        Item.rare = ItemRarityID.White;
        Item.value = Item.sellPrice(copper: 40);
    }

    private Vector2 first, second;
    private int count;
    private ulong lastStroke;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 origin = player.MountedCenter;
        Vector2 delta = Main.MouseWorld - origin;
        Vector2 direction = delta.SafeNormalize(velocity.SafeNormalize(Vector2.UnitX));
        float length = MathHelper.Clamp(delta.Length(), 12, 480);
        float reach = 0;
        while (reach < length)
        {
            float next = System.Math.Min(reach + 6, length);
            if (!Collision.CanHitLine(origin + direction * reach, 1, 1, origin + direction * next, 1, 1))
                break;
            reach = next;
        }
        Vector2 end = origin + direction * reach;
        Projectile.NewProjectile(source, origin, Vector2.Zero, type, damage, knockback, player.whoAmI,
            end.X, end.Y);
        if (Main.GameUpdateCount - lastStroke > 150 || count > 0 && Vector2.DistanceSquared(first, end) > 1100 * 1100
            || count == 2 && Vector2.DistanceSquared(second, end) > 1100 * 1100)
            count = 0;
        lastStroke = Main.GameUpdateCount;
        if (++count == 1)
            first = end;
        else if (count == 2)
            second = end;
        else
        {
            count = 0;
            Projectile.NewProjectile(source, end, second - end, type, damage, knockback,
                player.whoAmI, first.X, first.Y, 1);
        }
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.StoneBlock, 20)
            .AddRecipeGroup(RecipeGroupID.Wood, 8)
            .AddIngredient(ItemID.FallenStar)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}
