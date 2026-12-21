using System;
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
    internal const string FullDraw = "FracturedRefrain:BlightFullDraw";
    internal bool Charged, Derived;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        // WyrmPlayerShot distinguishes primary and secondary modes at hit time.
        Derived = source is IEntitySource_OnHit ||
            projectile.ModProjectile is not WyrmPlayerShot && source is EntitySource_Parent { Entity: Projectile parent } &&
            !IsPrimaryShot(projectile, parent);
        if (source is not EntitySource_ItemUse_WithAmmo { Context: FullDraw, Item.ModItem: BlightboneBow })
            return;

        // NewProjectile clamps arrow-style velocities before OnSpawn. Double the
        // actual normal launch speed here, before vanilla sends SyncProjectile.
        Charged = true;
        Projectile arrow = projectile;
        arrow.velocity *= 2;
        if (arrow.penetrate > 0)
            arrow.maxPenetrate = arrow.penetrate = Math.Max(5, arrow.penetrate);
        if (!arrow.usesIDStaticNPCImmunity)
        {
            arrow.usesLocalNPCImmunity = true;
            arrow.localNPCHitCooldown = -1;
        }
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
