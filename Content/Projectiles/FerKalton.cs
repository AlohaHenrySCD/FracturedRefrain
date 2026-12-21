using System;
using System.IO;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FerKalton : ModProjectile
{
    public const int BaseDurability = 1200;
    public const int MaxStackLevel = 3;
    private const int WaltzDuration = 40;
    private const float WaltzRadius = 150f;

    // ai[0] = owner Fer NPC.whoAmI
    // ai[1] = 0 (cruising/lunging) or 1..40 (Bump-Bump Waltz detonation countdown)
    // ai[2] = patrol orbit phase offset
    public int Durability = BaseDurability;
    public int StackLevel = 1;
    public bool DetonatedByFer;

    public bool IsDetonating => Projectile.ai[1] > 0f;

    public int OwnerFerWhoAmI => (int)Projectile.ai[0];

    public static bool IsNonBossHostileCategory(NPC target)
    {
        if (target is null || target.friendly || target.townNPC || target.CountsAsACritter || target.immortal)
        {
            return false;
        }

        if (target.boss || NPCID.Sets.ShouldBeCountedAsBoss[target.type] || IsStandaloneBossPart(target))
        {
            return false;
        }

        if (target.realLife >= 0 && target.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[target.realLife];
            if (head is not null && head.type > NPCID.None && (head.boss || NPCID.Sets.ShouldBeCountedAsBoss[head.type] || IsStandaloneBossPart(head)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsStandaloneBossPart(NPC npc)
    {
        if (npc.ModNPC is AzureLoongClawHitbox or LoongThunderNode or WeaveWardOrb)
        {
            return true;
        }

        return npc.type switch
        {
            NPCID.SkeletronHand
                or NPCID.PrimeCannon
                or NPCID.PrimeSaw
                or NPCID.PrimeVice
                or NPCID.PrimeLaser
                or NPCID.GolemHead
                or NPCID.GolemHeadFree
                or NPCID.GolemFistLeft
                or NPCID.GolemFistRight
                or NPCID.MoonLordHead
                or NPCID.MoonLordHand
                or NPCID.MoonLordFreeEye
                or NPCID.Creeper
                or NPCID.PlanterasHook
                or NPCID.PlanterasTentacle
                or NPCID.PirateShipCannon
                or NPCID.MartianSaucerCannon
                or NPCID.MartianSaucerTurret
                or NPCID.TheHungry
                or NPCID.TheHungryII
                or NPCID.CultistBossClone
                or NPCID.CultistDragonHead
                or NPCID.CultistDragonBody1
                or NPCID.CultistDragonBody2
                or NPCID.CultistDragonBody3
                or NPCID.CultistDragonBody4
                or NPCID.CultistDragonTail
                or NPCID.AncientCultistSquidhead
                or NPCID.AncientLight
                or NPCID.AncientDoom
                or NPCID.Probe
                or NPCID.EaterofWorldsHead
                or NPCID.EaterofWorldsBody
                or NPCID.EaterofWorldsTail => true,
            _ => false
        };
    }

    public static bool IsValidNonBossTarget(NPC target)
    {
        return target is not null
            && target.active
            && !target.dontTakeDamage
            && IsNonBossHostileCategory(target);
    }

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 4;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.npcProj = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 1080;
        Projectile.netImportant = true;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (IsDetonating || !IsValidNonBossTarget(target))
        {
            return false;
        }

        return null;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Durability);
        writer.Write((byte)Math.Clamp(StackLevel, 1, MaxStackLevel));
        writer.Write(DetonatedByFer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Durability = reader.ReadInt32();
        StackLevel = Math.Clamp((int)reader.ReadByte(), 1, MaxStackLevel);
        DetonatedByFer = reader.ReadBoolean();
    }

    public void ApplyStackUp()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsDetonating)
        {
            return;
        }

        if (StackLevel < MaxStackLevel)
        {
            StackLevel++;
        }

        Durability = BaseDurability;
        if (Projectile.timeLeft < 1080)
        {
            Projectile.timeLeft = 1080;
        }

        Projectile.netUpdate = true;
    }

    public void TakeTransferredDamage(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsDetonating || amount <= 0)
        {
            return;
        }

        Durability -= amount;
        if (Durability <= 0)
        {
            Durability = 0;
            TriggerWaltzDetonation(byFer: false);
            return;
        }

        Projectile.netUpdate = true;
    }

    public void TriggerWaltzDetonation(bool byFer)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Projectile.ai[1] > 0f)
        {
            return;
        }

        Projectile.ai[1] = WaltzDuration;
        Projectile.timeLeft = WaltzDuration + 2;
        DetonatedByFer = byFer;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        int ownerIdx = OwnerFerWhoAmI;
        if (ownerIdx < 0 || ownerIdx >= Main.maxNPCs)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.Kill();
            }

            return;
        }

        NPC ownerNpc = Main.npc[ownerIdx];
        if (!ownerNpc.active || ownerNpc.ModNPC is not Fer fer || fer.IsRetreating || ownerNpc.IsShimmerVariant)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.Kill();
            }

            return;
        }

        Projectile.scale = 1f + (StackLevel - 1) * 0.14f;

        if (Projectile.ai[1] > 0f)
        {
            UpdateWaltzDetonation(fer);
            return;
        }

        UpdateCruiseAndLunge(ownerNpc, fer);
    }

    private void UpdateCruiseAndLunge(NPC ownerNpc, Fer fer)
    {
        Projectile.damage = (int)(145 * (1f + 0.25f * (StackLevel - 1)));
        Projectile.knockBack = 6.5f;

        if (Main.netMode != NetmodeID.MultiplayerClient && (Projectile.timeLeft <= 42 || Durability <= 0))
        {
            TriggerWaltzDetonation(byFer: false);
            return;
        }

        Vector2 domainCenter = ownerNpc.Center;
        float domainRadius = fer.CurrentDomainRadius;
        float domainRadiusSq = domainRadius * domainRadius;

        NPC bestTarget = null;
        float bestDistSq = float.MaxValue;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsValidNonBossTarget(npc))
            {
                continue;
            }

            if (Vector2.DistanceSquared(npc.Center, domainCenter) > domainRadiusSq)
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestTarget = npc;
            }
        }

        if (bestTarget is not null)
        {
            Vector2 desired = (bestTarget.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * 12.5f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
        }
        else
        {
            float angle = (float)Main.GameUpdateCount * 0.045f + Projectile.ai[2];
            float orbitRadius = 120f + MathF.Sin(angle * 0.65f + Projectile.identity * 0.9f) * 58f;
            float hopY = -MathF.Abs(MathF.Sin(angle * 2.3f)) * 22f;
            Vector2 patrolPos = domainCenter + new Vector2(
                MathF.Cos(angle) * orbitRadius,
                MathF.Sin(angle) * orbitRadius * 0.55f + hopY - 12f);

            Vector2 toPatrol = patrolPos - Projectile.Center;
            float dist = toPatrol.Length();
            if (dist > 6f)
            {
                float speed = MathHelper.Clamp(dist * 0.11f, 2.6f, 8.8f);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, toPatrol / dist * speed, 0.12f);
            }
            else
            {
                Projectile.velocity *= 0.92f;
            }
        }

        float maxRange = domainRadius + 40f;
        if (Vector2.DistanceSquared(Projectile.Center, domainCenter) > maxRange * maxRange)
        {
            Vector2 returnVel = (domainCenter - Projectile.Center).SafeNormalize(Vector2.Zero) * 14f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, returnVel, 0.22f);
        }

        if (MathF.Abs(Projectile.velocity.X) > 0.2f)
        {
            Projectile.spriteDirection = Projectile.velocity.X >= 0f ? -1 : 1;
        }

        float targetTilt = MathHelper.Clamp(Projectile.velocity.X * 0.028f, -0.24f, 0.24f);
        Projectile.rotation = MathHelper.Lerp(Projectile.rotation, targetTilt, 0.18f);

        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.frameCounter++;
            if (Projectile.frameCounter >= 7)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = Projectile.frame == 0 ? 1 : 0;
            }

            Lighting.AddLight(Projectile.Center, 0.18f, 0.34f, 0.36f);

            if (Main.rand.NextBool(StackLevel >= 2 ? 7 : 12))
            {
                int dustType = StackLevel >= 3 && Main.rand.NextBool(2)
                    ? DustID.Enchanted_Gold
                    : (Main.rand.NextBool(3) ? DustID.DungeonSpirit : DustID.Cloud);
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    dustType,
                    -Projectile.velocity.X * 0.15f,
                    -Projectile.velocity.Y * 0.15f - 0.3f,
                    110,
                    default,
                    Main.rand.NextFloat(0.65f, 0.95f));
                dust.noGravity = true;
            }
        }
    }

    private void UpdateWaltzDetonation(Fer fer)
    {
        int timer = (int)Projectile.ai[1];
        Projectile.velocity *= 0.88f;
        Projectile.rotation += 0.44f;

        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.frameCounter++;
            if (Projectile.frameCounter >= 3)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = Projectile.frame == 2 ? 3 : 2;
            }
            else if (Projectile.frame < 2)
            {
                Projectile.frame = 2;
            }

            Lighting.AddLight(Projectile.Center, 0.38f, 0.72f, 0.68f);

            if (timer == WaltzDuration - 1)
            {
                SoundEngine.PlaySound(SoundID.Item25 with { Volume = 0.65f, Pitch = 0.25f }, Projectile.Center);
            }

            if (timer % 2 == 0)
            {
                SpawnWaltzDustBurst(3);
            }

            if (timer is 36 or 24 or 12)
            {
                SpawnWaltzRingDust();
                SoundEngine.PlaySound(SoundID.Item28 with { Volume = 0.42f, Pitch = 0.35f }, Projectile.Center);
            }
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (timer is 36 or 24 or 12)
            {
                int waltzDamage = (int)(210 * (1f + 0.35f * (StackLevel - 1)));
                float radiusSq = WaltzRadius * WaltzRadius;
                foreach (NPC target in Main.ActiveNPCs)
                {
                    if (!IsValidNonBossTarget(target))
                    {
                        continue;
                    }

                    if (Vector2.DistanceSquared(Projectile.Center, target.Center) > radiusSq)
                    {
                        continue;
                    }

                    int hitDir = target.Center.X >= Projectile.Center.X ? 1 : -1;
                    target.SimpleStrikeNPC(waltzDamage, hitDir, crit: false, knockBack: 7.5f, noPlayerInteraction: true);
                }
            }

            if (timer == 1)
            {
                if (DetonatedByFer || Main.rand.NextFloat() < 0.40f)
                {
                    fer.TryRespawnKaltonNear(Projectile.Center, Projectile.whoAmI);
                }
            }
        }

        Projectile.ai[1]--;
        if (Projectile.ai[1] <= 0f && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.Kill();
        }
    }

    private void SpawnWaltzDustBurst(int count)
    {
        for (int i = 0; i < count; i++)
        {
            int dustType = (i % 3) switch
            {
                0 => DustID.DungeonSpirit,
                1 => DustID.Enchanted_Gold,
                _ => DustID.Cloud
            };

            Vector2 vel = Main.rand.NextVector2CircularEdge(3.4f, 3.4f) * Main.rand.NextFloat(0.65f, 1.35f);
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                dustType,
                vel,
                90,
                default,
                Main.rand.NextFloat(0.85f, 1.25f));
            dust.noGravity = true;
        }
    }

    private void SpawnWaltzRingDust()
    {
        const int points = 16;
        for (int i = 0; i < points; i++)
        {
            float angle = MathHelper.TwoPi * i / points;
            Vector2 dir = angle.ToRotationVector2();
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center + dir * 24f,
                dustType,
                dir * 5.2f,
                80,
                default,
                Main.rand.NextFloat(0.95f, 1.25f));
            dust.noGravity = true;
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        for (int i = 0; i < 8; i++)
        {
            int dustType = i % 3 == 0 ? DustID.DungeonSpirit : DustID.Cloud;
            Vector2 vel = Main.rand.NextVector2Circular(2.2f, 2.2f);
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                dustType,
                vel,
                110,
                default,
                Main.rand.NextFloat(0.8f, 1.1f));
            dust.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle sourceRect = texture.Frame(1, Main.projFrames[Type], 0, Projectile.frame);
        Vector2 origin = sourceRect.Size() * 0.5f;
        Vector2 drawPos = Projectile.Center - Main.screenPosition;

        if (StackLevel >= 2)
        {
            DrawStackHalo(drawPos);
        }

        if (IsDetonating)
        {
            DrawWaltzDetonationVfx(drawPos);
        }

        SpriteEffects effects = Projectile.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Color tint = IsDetonating
            ? Color.Lerp(lightColor, new Color(255, 245, 215), 0.35f)
            : Projectile.GetAlpha(lightColor);

        Main.EntitySpriteDraw(
            texture,
            drawPos,
            sourceRect,
            tint,
            Projectile.rotation,
            origin,
            Projectile.scale,
            effects,
            0);

        return false;
    }

    private void DrawStackHalo(Vector2 center)
    {
        float time = (float)Main.GameUpdateCount * 0.05f + Projectile.identity;
        float pulse = 0.92f + 0.08f * MathF.Sin(time * 2.4f);
        bool maxStack = StackLevel >= MaxStackLevel;

        Color primaryColor = maxStack
            ? new Color(236, 198, 114, 0)
            : new Color(56, 186, 176, 0);
        Color accentColor = new Color(72, 206, 196, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            float bloomScale = (maxStack ? 0.30f : 0.24f) * pulse * Projectile.scale;
            Main.EntitySpriteDraw(
                bloomTex,
                center,
                null,
                primaryColor * (maxStack ? 0.42f : 0.34f),
                0f,
                bloomTex.Size() * 0.5f,
                bloomScale,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D starTex))
        {
            Vector2 starOrigin = starTex.Size() * 0.5f;
            float radius = (19f + (StackLevel - 1) * 4f + MathF.Sin(time * 2f) * 1.5f) * Projectile.scale;
            int flareCount = maxStack ? 4 : 3;
            for (int i = 0; i < flareCount; i++)
            {
                float a = -time * 1.15f + MathHelper.TwoPi * i / flareCount;
                Vector2 pos = center + a.ToRotationVector2() * radius;
                Color flareColor = maxStack && i % 2 == 0 ? primaryColor : accentColor;
                float flareScale = (maxStack ? 0.11f : 0.085f) * pulse;
                Main.EntitySpriteDraw(
                    starTex,
                    pos,
                    null,
                    flareColor * 0.72f,
                    a,
                    starOrigin,
                    flareScale,
                    SpriteEffects.None,
                    0);
            }
        }
    }

    private void DrawWaltzDetonationVfx(Vector2 center)
    {
        float timer = Projectile.ai[1];
        float progress = MathHelper.Clamp(1f - timer / WaltzDuration, 0f, 1f);
        float envelope = MathF.Min(1f, progress * 5f) * MathF.Min(1f, (1f - progress) * 4.5f + 0.15f);

        Color softWhite = new Color(244, 248, 255, 0);
        Color tealColor = new Color(56, 206, 196, 0);
        Color goldColor = new Color(248, 214, 126, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Main.EntitySpriteDraw(
                bloomTex,
                center,
                null,
                tealColor * (0.40f * envelope),
                0f,
                bloomTex.Size() * 0.5f,
                0.42f * Projectile.scale,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.MagicVortex, out Texture2D vortexTex))
        {
            Vector2 vortexOrigin = vortexTex.Size() * 0.5f;
            float spin = progress * MathHelper.TwoPi * 3.8f;
            float baseScale = (0.38f + 0.10f * MathF.Sin(progress * MathHelper.Pi)) * Projectile.scale;

            Main.EntitySpriteDraw(
                vortexTex,
                center,
                null,
                tealColor * (0.78f * envelope),
                spin,
                vortexOrigin,
                baseScale,
                SpriteEffects.None,
                0);

            Main.EntitySpriteDraw(
                vortexTex,
                center,
                null,
                softWhite * (0.58f * envelope),
                -spin * 1.35f + 0.7f,
                vortexOrigin,
                baseScale * 0.74f,
                SpriteEffects.FlipHorizontally,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float maxRingScale = (WaltzRadius * 2f) / 256f;

            for (int pulseIdx = 0; pulseIdx < 3; pulseIdx++)
            {
                float pulseStart = 35f - pulseIdx * 12f;
                if (timer > pulseStart || timer <= pulseStart - 12f)
                {
                    continue;
                }

                float waveT = (pulseStart - timer) / 12f;
                float ease = 1f - MathF.Pow(1f - waveT, 3f);
                float fade = 1f - waveT;
                float ringScale = MathHelper.Lerp(0.16f, maxRingScale, ease);
                Color ringColor = pulseIdx == 2 ? goldColor : tealColor;

                Main.EntitySpriteDraw(
                    shockTex,
                    center,
                    null,
                    ringColor * (0.78f * fade),
                    0f,
                    shockOrigin,
                    ringScale,
                    SpriteEffects.None,
                    0);

                Main.EntitySpriteDraw(
                    shockTex,
                    center,
                    null,
                    softWhite * (0.55f * fade),
                    0f,
                    shockOrigin,
                    ringScale * 0.90f,
                    SpriteEffects.None,
                    0);
            }
        }
    }
}
