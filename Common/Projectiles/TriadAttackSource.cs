using FracturedRefrain.Content.Items.Weapons;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Projectiles;

// Only the firing player resolves hits. Special ammunition owns all of its ai slots.
public sealed class TriadAttackSource : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal bool BlightArrow, Derived;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        // WyrmPlayerShot distinguishes primary and secondary modes at hit time.
        Derived = source is IEntitySource_OnHit ||
            projectile.ModProjectile is not WyrmPlayerShot && source is EntitySource_Parent { Entity: Projectile parent } &&
            !IsPrimaryShot(projectile, parent);
        BlightArrow = projectile.ModProjectile is not WyrmPlayerShot &&
            source is EntitySource_ItemUse_WithAmmo { Item.ModItem: BlightboneBow };
        // Restore launch speed after vanilla's arrow clamp without changing special ammo AI or penetration.
        if (BlightArrow && projectile.velocity.LengthSquared() > 0)
            projectile.velocity = Microsoft.Xna.Framework.Vector2.Normalize(projectile.velocity) * 24;
    }

    private static bool IsPrimaryShot(Projectile shot, Projectile parent)
    {
        if (parent.ModProjectile is WyrmPlayerShot { Derived: true })
            return false;
        if (ProjectileID.Sets.MinionShot[shot.type] || ProjectileID.Sets.SentryShot[shot.type])
            return true;
        // Last Prism emits its lasers before assigning heldProj on its first tick.
        return parent.owner == shot.owner && (uint)shot.owner < Main.maxPlayers &&
            (parent.damage == 0 || Main.player[shot.owner].heldProj == parent.whoAmI ||
                parent.type == ProjectileID.LastPrism && shot.type == ProjectileID.LastPrismLaser);
    }
}
