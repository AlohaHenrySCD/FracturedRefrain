using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class DawnweaversShears : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 56;
        Item.damage = 600;
        Item.crit = 8;
        Item.knockBack = 5f;
        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.rare = ItemRarityID.Red;
        Item.noMelee = Item.noUseGraphic = true;
        // All input and both fixed action lengths belong to the persistent holdout.
        Item.useStyle = ItemUseStyleID.None;
        Item.useTime = Item.useAnimation = DawnweaverHoldout.CutDuration;
    }

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage) =>
        damage = damage.CombineWith(player.GetDamage(DamageClass.Ranged));

    public override void HoldItem(Player player)
    {
        int type = ModContent.ProjectileType<DawnweaverHoldout>();
        if (player.whoAmI != Main.myPlayer || player.dead || player.ownedProjectileCounts[type] > 0)
            return;

        float angle = (Main.MouseWorld - player.MountedCenter).ToRotation();
        Projectile.NewProjectile(player.GetSource_ItemUse(Item), player.MountedCenter, Vector2.Zero,
            type, 0, 0f, player.whoAmI, angle);
    }

    internal static void ApplyRangedStats(Projectile shot, Player player)
    {
        // The item-use source supplied melee stats. Replace those bonuses for each ranged hit.
        Item weapon = player.HeldItem;
        float crit = weapon.crit + player.GetTotalCritChance(DamageClass.Ranged);
        CombinedHooks.ModifyWeaponCrit(player, weapon, ref crit);
        shot.CritChance = (int)(crit + 0.000005f);
        shot.ArmorPenetration = weapon.ArmorPenetration + (int)player.GetTotalArmorPenetration(DamageClass.Ranged);
    }
}
