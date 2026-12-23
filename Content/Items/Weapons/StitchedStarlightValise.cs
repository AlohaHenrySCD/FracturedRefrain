using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class StitchedStarlightValise : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 56;
        Item.height = 46;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 420;
        Item.crit = 8;
        Item.knockBack = 2.5f;
        Item.mana = 10;
        Item.useTime = Item.useAnimation = 15;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.autoReuse = true;
        Item.shootSpeed = 19f;
        Item.shoot = ModContent.ProjectileType<StitchedStarlightStream>();
        Item.rare = ItemRarityID.Red;
        Item.UseSound = SoundID.Item117 with { Volume = 0.42f, Pitch = 0.1f, PitchVariance = 0.12f };
    }

    public override Vector2? HoldoutOffset() => new Vector2(-4f, 4f);

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        // The incoming magic modifier already includes Generic.
        damage = damage.CombineWith(player.GetDamage(DamageClass.Summon));
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        NPC target = FindTarget(position, Main.MouseWorld);
        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        // A lock permits limited steering after launch. Always start along the player's aim.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 muzzle = position + new Vector2(-aim.Y, aim.X) * (9f * side);
            if (!Collision.CanHitLine(position, 1, 1, muzzle, 1, 1))
                muzzle = position;
            Projectile.NewProjectile(source, muzzle, velocity, type, damage, knockback,
                player.whoAmI, side, target == null ? 0 : target.whoAmI + 1);
        }

        int occupied = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.ModProjectile is StitchedKalton kalton)
                occupied |= 1 << kalton.Slot;

        for (int slot = 0; slot < StitchedKalton.Count; slot++)
        {
            if ((occupied & (1 << slot)) != 0)
                continue;

            Vector2 leap = new((slot - 1) * 6f, -8f);
            Projectile.NewProjectile(source, position, leap, ModContent.ProjectileType<StitchedKalton>(),
                damage, knockback, player.whoAmI, slot);
        }
        return false;
    }

    private static NPC FindTarget(Vector2 origin, Vector2 cursor)
    {
        NPC best = null;
        float nearest = 96f * 96f;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float distance = npc.DistanceSQ(cursor);
            if (distance > nearest || !npc.CanBeChasedBy() ||
                !Collision.CanHitLine(origin, 1, 1, npc.Center, 1, 1))
                continue;

            best = npc;
            nearest = distance;
        }
        return best;
    }
}
