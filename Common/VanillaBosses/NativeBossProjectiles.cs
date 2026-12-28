using System.IO;
using FracturedRefrain.Common.Projectiles;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.VanillaBosses;

// Separate from the speed whitelist: stationary hazards, beams and descendants
// also deal increased damage. Keep the raw value intact for splitting projectiles.
public sealed class NativeBossDamage : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private bool fromBoss;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        lateInstantiation && entity.type < ProjectileID.Count && NativeBossProjectiles.IsHostileSource(entity) &&
        VanillaBossSystem.IsEnabled;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        fromBoss = NativeBossProjectiles.NativeParent(projectile, source) switch
        {
            NPC { active: true } npc => NativeBossMovement.Fires(npc.type),
            // A zero-damage carrier may spawn its damaging children during Kill.
            Projectile parent => parent.TryGetGlobalProjectile(out NativeBossDamage origin) && origin.fromBoss,
            _ => false
        };
    }

    public override void ModifyHitPlayer(Projectile projectile, Player target, ref Player.HurtModifiers modifiers)
    {
        if (fromBoss && projectile.hostile && !projectile.friendly)
            modifiers.SourceDamage *= BossRules.ShotDamage;
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bits, BinaryWriter writer) =>
        bits.WriteBit(fromBoss);

    public override void ReceiveExtraAI(Projectile projectile, BitReader bits, BinaryReader reader) =>
        fromBoss = bits.ReadBit();
}

public sealed class NativeBossProjectiles : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private bool fromBoss;

    // A null source checks just the projectile type when tML builds its hook lists.
    private static bool Matches(int type, int? source = null) => type switch
    {
        ProjectileID.Skull => source is null or NPCID.SkeletronHead,
        ProjectileID.EyeLaser => source is null or NPCID.WallofFleshEye or NPCID.Retinazer,
        ProjectileID.DeerclopsRangedProjectile or ProjectileID.InsanityShadowHostile => source is null or NPCID.Deerclops,
        ProjectileID.QueenSlimeGelAttack => source is null or NPCID.QueenSlimeBoss,
        ProjectileID.DeathLaser => source is null or NPCID.TheDestroyerBody or NPCID.Retinazer or NPCID.PrimeLaser,
        ProjectileID.PinkLaser => source is null or NPCID.Probe,
        ProjectileID.CursedFlameHostile or ProjectileID.EyeFire => source is null or NPCID.Spazmatism,
        ProjectileID.BombSkeletronPrime => source is null or NPCID.PrimeCannon,
        ProjectileID.SeedPlantera or ProjectileID.PoisonSeedPlantera or ProjectileID.ThornBall => source is null or NPCID.Plantera,
        ProjectileID.Fireball or ProjectileID.EyeBeam => source is null or NPCID.GolemHead or NPCID.GolemHeadFree,
        ProjectileID.SharknadoBolt => source is null or NPCID.DukeFishron,
        ProjectileID.DD2BetsyFireball => source is null or NPCID.DD2Betsy,
        ProjectileID.SaucerLaser => source is null or NPCID.MartianSaucerTurret,
        ProjectileID.SaucerMissile => source is null or NPCID.MartianSaucerCannon,
        ProjectileID.SaucerScrap => source is null or NPCID.MartianSaucer,
        ProjectileID.HallowBossLastingRainbow or ProjectileID.HallowBossRainbowStreak or
            ProjectileID.FairyQueenLance => source is null or NPCID.HallowBoss,
        ProjectileID.CultistBossFireBall or ProjectileID.CultistBossFireBallClone or
            ProjectileID.CultistBossIceMist or ProjectileID.CultistBossLightningOrb => source is null or NPCID.CultistBoss,
        ProjectileID.CultistBossLightningOrbArc => source is null, // The orb, never an NPC, fires the arc.
        ProjectileID.PhantasmalEye or ProjectileID.PhantasmalSphere => source is null or NPCID.MoonLordHand or NPCID.MoonLordFreeEye,
        ProjectileID.PhantasmalBolt => source is null or NPCID.MoonLordHand or NPCID.MoonLordHead or NPCID.MoonLordFreeEye,
        ProjectileID.MoonBoulder => source is null or NPCID.MoonLordHead,
        _ => false
    };

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        Matches(entity.type) && VanillaBossSystem.IsEnabled;

    // The Vortex Pillar's zero-damage portal has both flags. Only its hostile
    // lightning can receive the bonus, and only when the pillar made the portal.
    internal static bool IsHostileSource(Projectile shot) =>
        shot.hostile && (!shot.friendly || shot.type == ProjectileID.VortexVortexLightning);

    internal static Entity NativeParent(Projectile shot, IEntitySource source) =>
        Main.netMode != NetmodeID.MultiplayerClient && IsHostileSource(shot) &&
        shot.owner == Main.myPlayer && source is EntitySource_Parent { Context: null } parent &&
        parent.GetType() == typeof(EntitySource_Parent) ? parent.Entity : null;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        Entity parent = NativeParent(projectile, source);
        if (projectile.type == ProjectileID.CultistBossLightningOrbArc)
        {
            if (parent is Projectile { type: ProjectileID.CultistBossLightningOrb, active: true } orb &&
                orb.TryGetGlobalProjectile(out NativeBossProjectiles origin) && origin.fromBoss)
                projectile.velocity *= BossPace.Speed;
            return;
        }
        if (parent is not NPC { active: true } npc || !Matches(projectile.type, npc.type))
            return;

        fromBoss = true;
        // Preserve the formation until the hand or true eye explicitly releases it.
        // The cultist's stationary orb is only a source marker for its lightning.
        if (projectile.type is ProjectileID.PhantasmalSphere or ProjectileID.CultistBossLightningOrb)
            return;
        projectile.velocity *= BossPace.Speed;
    }

    // These vanilla AIs clamp, steer towards or overwrite an absolute speed.
    // Run their calculations in vanilla units and scale only the resulting flight.
    private static bool ControlsSpeed(int type) => type is ProjectileID.Skull or
        ProjectileID.InsanityShadowHostile or ProjectileID.SharknadoBolt or ProjectileID.PhantasmalEye or
        ProjectileID.HallowBossRainbowStreak or ProjectileID.FairyQueenLance or ProjectileID.SaucerMissile;

    public override bool PreAI(Projectile projectile)
    {
        if (fromBoss && ControlsSpeed(projectile.type))
            projectile.velocity /= BossPace.Speed;
        return true;
    }

    public override void PostAI(Projectile projectile)
    {
        if (!fromBoss || !projectile.active)
            return;
        if (ControlsSpeed(projectile.type))
            projectile.velocity *= BossPace.Speed;
        else if (projectile.type == ProjectileID.PhantasmalSphere && projectile.ai[0] == -1f &&
            Main.netMode != NetmodeID.MultiplayerClient)
        {
            fromBoss = false;
            projectile.velocity *= BossPace.Speed;
            projectile.netUpdate = true;
        }
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bits, BinaryWriter writer)
    {
        if (ControlsSpeed(projectile.type))
            bits.WriteBit(fromBoss);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bits, BinaryReader reader)
    {
        if (ControlsSpeed(projectile.type))
            fromBoss = bits.ReadBit();
    }
}
