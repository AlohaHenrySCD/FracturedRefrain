using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

// One native damage pass per hit, including each of the three stitches on a single target.
public sealed class DawnweaverStrike : ModProjectile
{
    private bool resolving;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.friendly = Projectile.hide = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 1;
    }

    public override void OnSpawn(IEntitySource source)
    {
        Projectile.DamageType = Projectile.ai[1] == 1f ? DamageClass.Melee : DamageClass.Ranged;
        if (Projectile.owner == Main.myPlayer && Projectile.ai[1] == 0f)
            DawnweaversShears.ApplyRangedStats(Projectile, Main.player[Projectile.owner]);
    }

    internal static void Hit(Player owner, NPC target, int damage, bool melee = false)
    {
        if (owner.whoAmI != Main.myPlayer || !DawnweaverHoldout.Valid(target))
            return;
        Item weapon = owner.HeldItem;
        int index = Projectile.NewProjectile(owner.GetSource_ItemUse(weapon), target.Center, Vector2.Zero,
            ModContent.ProjectileType<DawnweaverStrike>(), damage, owner.GetWeaponKnockback(weapon), owner.whoAmI,
            target.whoAmI, melee ? 1 : 0);
        if ((uint)index >= Main.maxProjectiles || !Main.projectile[index].active ||
            Main.projectile[index].ModProjectile is not DawnweaverStrike strike)
            return;

        strike.resolving = true;
        strike.Projectile.Damage();
        strike.resolving = false;
    }

    public override bool? CanDamage() => resolving ? null : false;
    public override bool? CanHitNPC(NPC target) => target.whoAmI == (int)Projectile.ai[0] ? null : false;
    public override bool CanHitPvp(Player target) => false;
    public override bool? CanCutTiles() => false;
}
