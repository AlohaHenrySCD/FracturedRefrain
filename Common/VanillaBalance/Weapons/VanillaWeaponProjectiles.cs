using System;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Weapons;

public sealed class VanillaWeaponProjectiles : GlobalProjectile
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.YoyosMaximumRange[ProjectileID.Terrarian] = 512f;
        ProjectileID.Sets.YoyosMaximumRange[ProjectileID.Kraken] = 480f;
        ProjectileID.Sets.YoyosMaximumRange[ProjectileID.TheEyeOfCthulhu] = 480f;
        ProjectileID.Sets.YoyosTopSpeed[ProjectileID.Terrarian] = 18f;
        ProjectileID.Sets.YoyosTopSpeed[ProjectileID.Kraken] = 18f;
        ProjectileID.Sets.YoyosTopSpeed[ProjectileID.TheEyeOfCthulhu] = 18f;
    }

    public override void SetDefaults(Projectile projectile)
    {
        switch (projectile.type)
        {
            case ProjectileID.Terrarian:
            case ProjectileID.Kraken:
                projectile.extraUpdates = 2;
                LocalCooldown(10 * projectile.MaxUpdates);
                break;
            case ProjectileID.TheEyeOfCthulhu:
                projectile.extraUpdates = 1;
                LocalCooldown(12 * projectile.MaxUpdates);
                break;
            case ProjectileID.TerrarianBeam:
                LocalCooldown(-1);
                break;
            case ProjectileID.Meowmere:
                projectile.penetrate = 3;
                LocalCooldown(-1);
                break;
            case ProjectileID.DD2SquireSonicBoom:
                projectile.penetrate = 3;
                break;
            case ProjectileID.StarWrath:
                projectile.penetrate = 1;
                break;
            case ProjectileID.GoldenShowerFriendly:
                projectile.penetrate = 2;
                break;
        }

        void LocalCooldown(int frames)
        {
            projectile.usesIDStaticNPCImmunity = false;
            projectile.usesLocalNPCImmunity = true;
            projectile.localNPCHitCooldown = frames;
        }
    }

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (projectile.type == ProjectileID.ZapinatorLaser)
            projectile.ai[2] = projectile.damage;

        if (source is not EntitySource_Parent { Entity: Projectile parent })
            return;

        if (projectile.type == ProjectileID.CrystalShard && parent.type == ProjectileID.CrystalBullet)
            projectile.damage = (int)(parent.damage * 0.275f);

        // Player.Counterweight spawns the glove's copy from the first yoyo before its
        // first sync. The AI immediately reuses ai[0] for aim, so check it only here.
        if (projectile.aiStyle == ProjAIStyleID.Yoyo && !projectile.counterweight &&
            projectile.type == parent.type && projectile.owner == parent.owner &&
            projectile.ai[0] == 1f && projectile.TryGetOwner(out Player owner) && owner.yoyoGlove)
            projectile.damage /= 2;
    }

    public override bool PreAI(Projectile projectile)
    {
        // AI_099_2 adds one per update. Keep one increment per tick, including on the second yoyo.
        if (projectile.type == ProjectileID.Terrarian && projectile.numUpdates >= 0 && projectile.owner == Main.myPlayer)
            projectile.localAI[1]--;
        return true;
    }

    public override void Load() => IL_Projectile.VanillaAI += AdjustRavenAttack;
    public override void Unload() => IL_Projectile.VanillaAI -= AdjustRavenAttack;

    private static void AdjustRavenAttack(ILContext il)
    {
        // Change the target speed before vanilla blends it with the previous velocity.
        // Scaling the result each tick can prevent the raven from turning after a hit.
        ILCursor c = new(il);
        c.GotoNext(MoveType.After, i => i.MatchLdfld<Projectile>(nameof(Projectile.aiStyle)),
            i => i.MatchLdcI4(ProjAIStyleID.Raven), i => i.MatchBneUn(out _));
        int speed = -1;
        c.GotoNext(MoveType.After, i => i.MatchStfld<Projectile>(nameof(Projectile.friendly)),
            i => i.MatchLdcR4(16f), i => i.MatchStloc(out speed));
        c.GotoNext(MoveType.After, i => i.MatchLdcR4(100f), i => i.MatchBgeUn(out _),
            i => i.MatchLdcR4(10f), i => i.MatchStloc(speed));
        c.GotoNext(MoveType.After, i => i.MatchLdloc(speed));
        c.EmitLdarg(0);
        c.EmitDelegate<Func<float, Projectile, float>>(RavenAttackSpeed);
    }

    private static float RavenAttackSpeed(float speed, Projectile projectile) =>
        projectile.type == ProjectileID.Raven ? (speed == 10f ? 25f : 35f) : speed;

    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!projectile.TryGetOwner(out Player owner))
            return;

        if (projectile.type == ProjectileID.ZapinatorLaser)
            LimitZapinatorDamage(projectile);

        // Vanilla scans tags after this hook. Consume the mark through the same
        // native removal packet first, skipping both the 1.75 bonus and the explosion.
        if (projectile.IsMinionOrSentryRelated && target.HasBuff(BuffID.FlameWhipEnemyDebuff))
        {
            target.RequestBuffRemoval(BuffID.FlameWhipEnemyDebuff);
            modifiers.SetCrit();
        }

        if (projectile.CountsAsClass(DamageClass.Summon) && CrossClassPenalty(owner))
            modifiers.FinalDamage *= 0.75f;
    }

    // Vanilla decays damage by 10% and rolls the multiplier before each hit, even
    // within one update. AI_001 uses ai[0] for gravity and ai[1] for tile collision.
    private static void LimitZapinatorDamage(Projectile projectile)
    {
        float previous = projectile.ai[2];
        bool spent = previous < 0f;
        if (spent && projectile.damage > -previous)
            projectile.damage /= 10;
        projectile.ai[2] = spent || projectile.damage > previous ? -projectile.damage : projectile.damage;
        projectile.netUpdate = true;
    }

    private static bool CrossClassPenalty(Player owner)
    {
        Item item = owner.HeldItem;
        if (DD2Event.Ongoing || item.IsAir || item.accessory || item.ammo != AmmoID.None ||
            item.useStyle == ItemUseStyleID.None || item.pick > 0 || item.axe > 0 || item.hammer > 0 ||
            item.CountsAsClass(DamageClass.Summon))
            return false;

        if (item.CountsAsClass(DamageClass.Magic))
            return owner.armor[0].type != ItemID.AncientBattleArmorHat ||
                owner.armor[1].type != ItemID.AncientBattleArmorShirt ||
                owner.armor[2].type != ItemID.AncientBattleArmorPants;

        return item.CountsAsClass(DamageClass.Melee) || item.CountsAsClass(DamageClass.Ranged)
            || item.CountsAsClass(DamageClass.Throwing);
    }
}
