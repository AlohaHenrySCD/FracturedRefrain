using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.UI;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Events;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Content.NPCs;

public sealed partial class Fer : ModNPC
{
    internal bool Defending { get; private set; }

    internal static int DefenseDamage(int peak) => peak * (NPC.downedMoonlord ? 150 :
        NPC.downedGolemBoss ? 120 : NPC.downedPlantBoss ? 100 : NPC.downedMechBossAny ? 80 :
        Main.hardMode ? 55 : 30) / 150;

    internal static int DefenseTier(int count, bool defending) =>
        count >= 8 ? 2 : count >= 5 || defending && count > 0 ? 1 : 0;

    private void EndDefense()
    {
        if (!Defending)
            return;
        Defending = false;
        if (NPC.ai[0] == 10f)
            NPC.ai[0] = NPC.ai[1] = NPC.localAI[3] = 0f;
        encoreTimer = 0;
        NPC.netUpdate = true;
    }

    private void RunAuthorityDomainLoop()
    {
        if (encoreCooldown > 0)
        {
            encoreCooldown--;
        }

        if (encoreShotTimer > 0)
        {
            encoreShotTimer--;
        }

        if (kaltonSpawnTimer > 0)
        {
            kaltonSpawnTimer--;
        }

        if (killKaltonCooldown > 0)
        {
            killKaltonCooldown--;
        }

        if (clockPulseTimer > 0)
        {
            clockPulseTimer--;
        }

        if (encoreTimer > 0)
        {
            encoreTimer--;
            if (encoreTimer == 0)
            {
                NPC.netUpdate = true;
            }
        }

        const float radiusSq = BaseDomainRadius * BaseDomainRadius;

        int threatCount = 0;
        NPC nearest1 = null;
        float distSq1 = float.MaxValue;
        NPC nearest2 = null;
        float distSq2 = float.MaxValue;
        NPC nearest3 = null;
        float distSq3 = float.MaxValue;

        foreach (NPC candidate in Main.ActiveNPCs)
        {
            if (!FerKalton.IsValidNonBossTarget(candidate) || !candidate.CanBeChasedBy(NPC))
            {
                continue;
            }

            float dSq = Vector2.DistanceSquared(NPC.Center, candidate.Center);
            if (dSq > radiusSq)
            {
                continue;
            }

            threatCount++;
            if (dSq < distSq1)
            {
                nearest3 = nearest2;
                distSq3 = distSq2;
                nearest2 = nearest1;
                distSq2 = distSq1;
                nearest1 = candidate;
                distSq1 = dSq;
            }
            else if (dSq < distSq2)
            {
                nearest3 = nearest2;
                distSq3 = distSq2;
                nearest2 = candidate;
                distSq2 = dSq;
            }
            else if (dSq < distSq3)
            {
                nearest3 = candidate;
                distSq3 = dSq;
            }
        }

        int tier = DefenseTier(threatCount, Defending);
        if (tier == 0)
        {
            EndDefense();
            return;
        }
        if (!Defending)
        {
            Defending = true;
            NPC.netUpdate = true;
        }

        // Keep the vanilla town throw animation, but own the launch. Vanilla
        // retargets bosses and multiplies damage again for difficulty and progress.
        if (NPC.ai[0] is 0f or 1f or 8f && NPC.velocity.Y == 0 && NPC.localAI[1] <= 0 &&
            Collision.CanHitLine(NPC.Center, 1, 1, nearest1.Center, 1, 1))
        {
            NPC.localAI[2] = NPC.ai[0];
            NPC.ai[0] = 10f;
            NPC.ai[1] = NPCID.Sets.AttackTime[Type];
            NPC.ai[2] = NPC.localAI[3] = 0f;
            NPC.direction = NPC.Center.X < nearest1.Center.X ? 1 : -1;
            NPC.netUpdate = true;
        }
        if (NPC.ai[0] == 10f && NPC.localAI[3] == 12f)
            FireSparkleAt(nearest1.Center, encore: false);

        int idleKaltons = 0;
        Projectile preferredDetonateKalton = null;
        float bestKaltonDistSq = float.MaxValue;
        int kaltonType = ModContent.ProjectileType<FerKalton>();

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != kaltonType || proj.ModProjectile is not FerKalton kalton || kalton.OwnerFerWhoAmI != NPC.whoAmI)
            {
                continue;
            }

            if (kalton.IsDetonating)
            {
                continue;
            }

            idleKaltons++;
            if (nearest1 is not null)
            {
                float dSq = Vector2.DistanceSquared(proj.Center, nearest1.Center);
                if (dSq < bestKaltonDistSq)
                {
                    bestKaltonDistSq = dSq;
                    preferredDetonateKalton = proj;
                }
            }
            else if (preferredDetonateKalton is null)
            {
                preferredDetonateKalton = proj;
            }
        }

        if (encoreTimer <= 0 && encoreCooldown <= 0 && tier == 2)
        {
            encoreTimer = EncoreDuration;
            encoreCooldown = EncoreCooldownDuration;
            encoreShotTimer = 10;
            NPC.netUpdate = true;

            for (int i = 0; i < 3; i++)
            {
                Vector2 offset = new Vector2(Main.rand.NextFloat(-72f, 72f), Main.rand.NextFloat(-48f, -10f));
                SpawnOrStackKalton(NPC.Center + offset, excludeProjWhoAmI: -1);
            }
        }

        // Skill 3: Empowered dual-target sparkle volley + periodic Kalton detonation
        if (encoreTimer > 0 && encoreShotTimer <= 0 && threatCount > 0)
        {
            encoreShotTimer = 22;
            encoreShotCount++;

            if (nearest1 is not null)
            {
                FireSparkleAt(nearest1.Center);
            }

            if (nearest2 is not null)
            {
                FireSparkleAt(nearest2.Center);
            }

            if (idleKaltons >= 2 && encoreShotCount % 2 == 0 && preferredDetonateKalton is not null)
            {
                FireSparkleAt(preferredDetonateKalton.Center);
            }
        }

        // Talent 1: Periodic Kalton summoning while non-boss enemies are inside domain
        if (threatCount > 0 && kaltonSpawnTimer <= 0)
        {
            kaltonSpawnTimer = encoreTimer > 0 ? 75 : 140;
            Vector2 offset = new Vector2(Main.rand.NextFloat(-56f, 56f), Main.rand.NextFloat(-44f, -8f));
            SpawnOrStackKalton(NPC.Center + offset, excludeProjWhoAmI: -1);
        }

        // Skill 2: Hush Little Alarm Clock — drowsy pulse on up to 3 nearest non-boss foes + sprout 1 Kalton
        if (threatCount > 0 && clockPulseTimer <= 0)
        {
            clockPulseTimer = ClockPulseInterval;

            if (nearest1 is not null)
            {
                FerDrowsyGlobalNPC.ApplyDrowsy(nearest1, DrowsyDuration, NPC.whoAmI);
                SpawnOrStackKalton(nearest1.Bottom + new Vector2(0f, -14f), excludeProjWhoAmI: -1);
            }

            if (nearest2 is not null)
            {
                FerDrowsyGlobalNPC.ApplyDrowsy(nearest2, DrowsyDuration, NPC.whoAmI);
            }

            if (nearest3 is not null)
            {
                FerDrowsyGlobalNPC.ApplyDrowsy(nearest3, DrowsyDuration, NPC.whoAmI);
            }
        }
    }

    private void FireSparkleAt(Vector2 targetPos, bool encore = true)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Defending || IsRetreating || NPC.IsShimmerVariant)
        {
            return;
        }

        Vector2 spawnPos = NPC.Center + new Vector2(0f, -6f);
        Vector2 dir = (targetPos - spawnPos).SafeNormalize(Vector2.UnitX * NPC.direction);
        Vector2 velocity = dir * (encore ? 14.5f : 11f) + new Vector2(0f, -1.1f);

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            velocity,
            ModContent.ProjectileType<FerSparkleTrick>(),
            DefenseDamage(encore ? 195 : 150),
            encore ? 5.5f : 6f,
            Main.myPlayer,
            ai0: encore ? 1f : 0f,
            ai1: NPC.whoAmI + 1);
    }

    public void TrySpawnOrStackKaltonFromKill(Vector2 killPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Defending || IsRetreating || NPC.IsShimmerVariant || killKaltonCooldown > 0)
        {
            return;
        }

        killKaltonCooldown = KillKaltonCooldownTicks;
        SpawnOrStackKalton(killPos, excludeProjWhoAmI: -1);
    }

    public void TryRespawnKaltonNear(Vector2 nearPos, int excludeProjWhoAmI)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Defending || IsRetreating || NPC.IsShimmerVariant)
        {
            return;
        }

        Vector2 spawnPos = nearPos + Main.rand.NextVector2Circular(24f, 24f);
        SpawnOrStackKalton(spawnPos, excludeProjWhoAmI);
    }

    private void SpawnOrStackKalton(Vector2 preferredPos, int excludeProjWhoAmI)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Defending || IsRetreating || NPC.IsShimmerVariant)
        {
            return;
        }

        int kaltonType = ModContent.ProjectileType<FerKalton>();
        int activeCount = 0;
        List<FerKalton> stackable = null;
        FerKalton lowestDurabilityMaxStack = null;

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.whoAmI == excludeProjWhoAmI || proj.type != kaltonType || proj.ModProjectile is not FerKalton kalton)
            {
                continue;
            }

            if (kalton.OwnerFerWhoAmI != NPC.whoAmI)
            {
                continue;
            }

            activeCount++;
            if (kalton.IsDetonating)
            {
                continue;
            }

            if (kalton.StackLevel < FerKalton.MaxStackLevel)
            {
                stackable ??= new List<FerKalton>(4);
                stackable.Add(kalton);
            }
            else if (lowestDurabilityMaxStack is null || kalton.Durability < lowestDurabilityMaxStack.Durability)
            {
                lowestDurabilityMaxStack = kalton;
            }
        }

        if (activeCount < CurrentKaltonCap)
        {
            Vector2 offset = preferredPos - NPC.Center;
            float maxOffset = CurrentDomainRadius * 0.85f;
            if (offset.LengthSquared() > maxOffset * maxOffset)
            {
                offset = offset.SafeNormalize(Vector2.UnitY * -1f) * maxOffset;
            }

            Vector2 spawnPos = NPC.Center + offset;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                spawnPos,
                Main.rand.NextVector2Circular(2.4f, 2.4f),
                kaltonType,
                DefenseDamage(145),
                6.5f,
                Main.myPlayer,
                ai0: NPC.whoAmI,
                ai1: 0f,
                ai2: Main.rand.NextFloat(MathHelper.TwoPi));
            return;
        }

        if (stackable is not null && stackable.Count > 0)
        {
            FerKalton chosen = stackable[Main.rand.Next(stackable.Count)];
            chosen.ApplyStackUp();
        }
        else if (lowestDurabilityMaxStack is not null)
        {
            lowestDurabilityMaxStack.ApplyStackUp();
        }
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (IsRetreating)
        {
            modifiers.FinalDamage *= 0f;
            modifiers.DisableKnockback();
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient || NPC.IsShimmerVariant)
        {
            return;
        }

        Projectile shieldProj = FindLowestDurabilityKalton();
        if (shieldProj is null)
        {
            return;
        }

        float transferRatio = encoreTimer > 0 ? 0.95f : 0.85f;
        int shieldProjWhoAmI = shieldProj.whoAmI;

        modifiers.ModifyHitInfo += (ref NPC.HitInfo hit) =>
        {
            if (shieldProjWhoAmI < 0 || shieldProjWhoAmI >= Main.maxProjectiles)
            {
                return;
            }

            Projectile proj = Main.projectile[shieldProjWhoAmI];
            if (!proj.active || proj.ModProjectile is not FerKalton kalton || kalton.IsDetonating)
            {
                return;
            }

            int transfer = (int)(hit.Damage * transferRatio);
            if (transfer <= 0)
            {
                return;
            }

            hit.Damage = Math.Max(1, hit.Damage - transfer);
            kalton.TakeTransferredDamage(transfer);

            transferBeamTarget = proj.Center;
            transferBeamTimer = 18;
            transferSeq++;
            NPC.netUpdate = true;
        };
    }

    private Projectile FindLowestDurabilityKalton()
    {
        int kaltonType = ModContent.ProjectileType<FerKalton>();
        Projectile bestProj = null;
        int lowestDurability = int.MaxValue;

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != kaltonType || proj.ModProjectile is not FerKalton kalton)
            {
                continue;
            }

            if (kalton.OwnerFerWhoAmI != NPC.whoAmI || kalton.IsDetonating)
            {
                continue;
            }

            if (kalton.Durability < lowestDurability)
            {
                lowestDurability = kalton.Durability;
                bestProj = proj;
            }
        }

        return bestProj;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !IsRetreating && NPC.life > 0 && NPC.life <= NPC.lifeMax * 0.25f)
        {
            EnterRetreatMode();
        }

        if (Main.netMode == NetmodeID.Server || IsRetreating)
        {
            return;
        }

        int count = NPC.life > 0 ? 2 : 12;
        int dustType = NPC.IsShimmerVariant ? DustID.ShimmerSpark : DustID.DungeonSpirit;
        for (int i = 0; i < count; i++)
        {
            Dust dust = Dust.NewDustDirect(
                NPC.position,
                NPC.width,
                NPC.height,
                dustType,
                Main.rand.NextFloat(-1.8f, 1.8f),
                Main.rand.NextFloat(-2.2f, 0.5f),
                100,
                default,
                Main.rand.NextFloat(0.8f, 1.15f));
            dust.noGravity = true;
        }
    }

    public override bool CheckDead()
    {
        NPC.life = Math.Max(1, NPC.lifeMax / 4);
        if (Main.netMode != NetmodeID.MultiplayerClient && !IsRetreating)
        {
            EnterRetreatMode();
        }

        return false;
    }

    private void EnterRetreatMode()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsRetreating)
        {
            return;
        }

        EndDefense();
        retreatState = (byte)(NPC.IsShimmerVariant ? 2 : 1);
        retreatSafeTimer = 0;
        encoreTimer = 0;
        NPC.dontTakeDamage = true;
        NPC.velocity = Vector2.Zero;

        int kaltonType = ModContent.ProjectileType<FerKalton>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == kaltonType && proj.ModProjectile is FerKalton kalton
                && kalton.OwnerFerWhoAmI == NPC.whoAmI && !kalton.IsDetonating)
            {
                proj.Kill();
            }
        }

        if (AnyActiveBoss() && !NPC.homeless)
        {
            int safeTileX = Math.Clamp(NPC.homeTileX, 10, Main.maxTilesX - 10);
            int safeTileY = Math.Clamp(NPC.homeTileY, 10, Main.maxTilesY - 10);
            Vector2 homePos = new(safeTileX * 16f + 8f - NPC.width * 0.5f, safeTileY * 16f - NPC.height);
            if (!Collision.SolidCollision(homePos, NPC.width, NPC.height))
            {
                NPC.position = homePos;
                NPC.velocity = Vector2.Zero;
            }
        }

        NPC.netUpdate = true;
    }

    private void ExitRetreatMode()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsRetreating)
        {
            return;
        }

        retreatState = 0;
        retreatSafeTimer = 0;
        NPC.life = NPC.lifeMax;
        NPC.dontTakeDamage = false;
        NPC.netUpdate = true;
    }

    private static bool AnyActiveBoss() => StarKnotBossSystem.BossPresent();

    private bool HasNearbyHostileThreat(float radius)
    {
        float radiusSq = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.townNPC || npc.CountsAsACritter || npc.damage <= 0)
            {
                continue;
            }

            if (Vector2.DistanceSquared(NPC.Center, npc.Center) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    public override bool ModifyDeathMessage(ref NetworkText customText, ref Color color)
    {
        if (NPC.IsShimmerVariant)
        {
            customText = NetworkText.FromKey(this.GetLocalizationKey("DeathMessageAlt"), NPC.GetFullNetName());
            color = new Color(185, 205, 225);
        }

        return true;
    }

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = NPC.IsShimmerVariant || IsRetreating ? 0 : DefenseDamage(150);
        knockback = 6f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 24;
        randExtraCooldown = 12;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = NPC.IsShimmerVariant || IsRetreating ? ProjectileID.None : ModContent.ProjectileType<FerSparkleTrick>();
        attackDelay = -1; // The authority fires on animation frame 12 above.
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 11f;
        gravityCorrection = 1.2f;
        randomOffset = 1.2f;
    }
}
