using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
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

[AutoloadHead]
public sealed partial class Fer : ModNPC
{
    public const string ShopName = "Shop";

    private const float BaseDomainRadius = 550f;
    private const float EncoreDomainRadius = 850f;
    private const int EncoreDuration = 720;
    private const int EncoreCooldownDuration = 1500;
    private const int RetreatSafeRequiredTicks = 240;
    private const float RetreatSafeCheckRadius = 420f;
    private const int ClockPulseInterval = 480;
    private const int DrowsyDuration = 108;
    private const int KillKaltonCooldownTicks = 45;

    private static int shimmerHeadIndex;
    private static Profiles.StackedNPCProfile npcProfile;
    private static Asset<Texture2D> barnabyTexture;
    private static Asset<Texture2D> suitcaseTexture;
    private static Asset<Texture2D> quiltTexture;

    // Local client dialogue pacing fields (per-NPC instance, never static)
    private bool hasGreetedLocally;
    private int rapidChatCount;
    private uint lastChatTick;

    // Client-side Barnaby smooth follow state (per-NPC instance, never static)
    private float barnabyOffsetX;
    private bool barnabyOffsetInitialized;

    // Synced authority combat/retreat state (per-NPC instance, never static)
    // retreatState: 0 = normal, 1 = normal suitcase hide, 2 = shimmer quilt hide
    private byte retreatState;
    private int encoreTimer;
    private byte transferSeq;

    // Authority-only combat & retreat timers (per-NPC instance, never static)
    private int retreatSafeTimer;
    private int encoreCooldown;
    private int encoreShotTimer;
    private int encoreShotCount;
    private int kaltonSpawnTimer;
    private int killKaltonCooldown;
    private int clockPulseTimer;

    // Client-only pure visual state (per-NPC instance, never static)
    private bool clientDomainActive;
    private float domainAlpha;
    private float visualDomainRadius = BaseDomainRadius;
    private float _encoreVisualBlend;
    private float encoreWaveProgress = 1f;
    private int pokeShakeTimer;
    private int transferBeamTimer;
    private Vector2 transferBeamTarget;
    private byte seenTransferSeq;
    private bool seenTransferSeqInitialized;
    private bool wasEncoreActiveClient;
    private int prevClientEncoreTimer;
    private byte prevClientRetreatState;
    private int retreatEnterAnimTimer;
    private int retreatExitAnimTimer;
    private byte lastRetreatKind = 1;
    private bool clientStateInitialized;

    public bool IsRetreating => retreatState != 0;

    public bool IsDomainActiveForVisual =>
        !IsRetreating && !NPC.IsShimmerVariant && (clientDomainActive || encoreTimer > 0 || domainAlpha > 0.05f);

    public bool IsEncoreActiveForVisual => !IsRetreating && !NPC.IsShimmerVariant && encoreTimer > 0;

    public float CurrentDomainRadius => encoreTimer > 0 ? EncoreDomainRadius : BaseDomainRadius;

    private int CurrentKaltonCap => encoreTimer > 0 ? 8 : 5;

    public override LocalizedText DeathMessage => this.GetLocalization("DeathMessage");

    public override void Load()
    {
        shimmerHeadIndex = Mod.AddNPCHeadTexture(Type, Texture + "_Shimmer_Head");
        if (!Main.dedServ)
        {
            barnabyTexture = ModContent.Request<Texture2D>(Texture + "_Barnaby");
            suitcaseTexture = ModContent.Request<Texture2D>(Texture + "_Suitcase");
            quiltTexture = ModContent.Request<Texture2D>(Texture + "_Quilt");
        }
    }

    public override void Unload()
    {
        npcProfile = null;
        barnabyTexture = null;
        suitcaseTexture = null;
        quiltTexture = null;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 25;

        NPCID.Sets.ExtraFramesCount[Type] = 9;
        NPCID.Sets.AttackFrameCount[Type] = 4;
        NPCID.Sets.DangerDetectRange[Type] = 700;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 70;
        NPCID.Sets.AttackAverageChance[Type] = 25;
        NPCID.Sets.HatOffsetY[Type] = 2;
        NPCID.Sets.ShimmerTownTransform[Type] = true;

        NPCID.Sets.NPCBestiaryDrawModifiers drawModifiers = new()
        {
            Velocity = 1f,
            Direction = -1
        };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, drawModifiers);

        NPC.Happiness
            .SetBiomeAffection<HallowBiome>(AffectionLevel.Love)
            .SetBiomeAffection<ForestBiome>(AffectionLevel.Like)
            .SetBiomeAffection<OceanBiome>(AffectionLevel.Dislike)
            .SetBiomeAffection<SnowBiome>(AffectionLevel.Hate)
            .SetNPCAffection(NPCID.PartyGirl, AffectionLevel.Love)
            .SetNPCAffection(NPCID.Guide, AffectionLevel.Like)
            .SetNPCAffection(NPCID.Nurse, AffectionLevel.Dislike)
            .SetNPCAffection(NPCID.TaxCollector, AffectionLevel.Hate);

        npcProfile = new Profiles.StackedNPCProfile(
            new Profiles.DefaultNPCProfile(Texture, NPCHeadLoader.GetHeadSlot(HeadTexture)),
            new Profiles.DefaultNPCProfile(Texture + "_Shimmer", shimmerHeadIndex)
        );

        ContentSamples.NpcBestiaryRarityStars[Type] = 3;
    }

    public override void SetDefaults()
    {
        NPC.townNPC = true;
        NPC.friendly = true;
        NPC.width = 18;
        NPC.height = 40;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 10;
        NPC.defense = 35;
        NPC.lifeMax = 600;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;

        AnimationType = NPCID.Guide;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(new IBestiaryInfoElement[]
        {
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheHallow,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface,
            new FlavorTextBestiaryInfoElement("Mods.FracturedRefrain.NPCs.Fer.Bestiary.Entry1"),
            new FlavorTextBestiaryInfoElement("Mods.FracturedRefrain.NPCs.Fer.Bestiary.Entry2")
        });
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(retreatState);
        writer.Write((short)Math.Clamp(encoreTimer, 0, EncoreDuration));
        writer.Write(transferSeq);
        writer.WriteVector2(transferBeamTarget);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        retreatState = reader.ReadByte();
        encoreTimer = Math.Clamp((int)reader.ReadInt16(), 0, EncoreDuration);
        transferSeq = reader.ReadByte();
        transferBeamTarget = reader.ReadVector2();

        NPC.dontTakeDamage = retreatState != 0;

        if (!seenTransferSeqInitialized)
        {
            seenTransferSeq = transferSeq;
            seenTransferSeqInitialized = true;
        }
        else if (transferSeq != seenTransferSeq)
        {
            seenTransferSeq = transferSeq;
            transferBeamTimer = 18;
        }
    }

    public override bool PreAI()
    {
        if (!IsRetreating)
        {
            return true;
        }

        NPC.dontTakeDamage = true;
        NPC.ai[0] = 0f;
        NPC.ai[1] = 0f;
        NPC.velocity.X *= 0.8f;
        if (MathF.Abs(NPC.velocity.X) < 0.05f)
        {
            NPC.velocity.X = 0f;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (!AnyActiveBoss() && !HasNearbyHostileThreat(RetreatSafeCheckRadius))
            {
                retreatSafeTimer++;
                if (retreatSafeTimer >= RetreatSafeRequiredTicks)
                {
                    ExitRetreatMode();
                }
            }
            else if (retreatSafeTimer > 0)
            {
                retreatSafeTimer = Math.Max(0, retreatSafeTimer - 2);
            }
        }

        if (Main.netMode != NetmodeID.Server)
        {
            UpdateClientVisualState(hasActiveDomainActivity: false);
        }

        return false;
    }

    public override void PostAI()
    {
        if (IsRetreating)
        {
            return;
        }

        if (NPC.IsShimmerVariant)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && encoreTimer > 0)
            {
                encoreTimer = 0;
                NPC.netUpdate = true;
            }

            if (Main.netMode != NetmodeID.Server)
            {
                UpdateClientVisualState(hasActiveDomainActivity: false);
            }

            return;
        }

        bool domainActiveForClient = encoreTimer > 0;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            RunAuthorityDomainLoop(out bool hasThreatOrKalton);
            domainActiveForClient |= hasThreatOrKalton;
            if (!domainActiveForClient)
                TryStepBackFromJug();
        }
        else
        {
            domainActiveForClient |= HasClientDomainActivity();
        }

        if (Main.netMode != NetmodeID.Server)
        {
            UpdateClientVisualState(domainActiveForClient);
        }
    }

    private void RunAuthorityDomainLoop(out bool hasThreatOrKalton)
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

        float radius = CurrentDomainRadius;
        float radiusSq = radius * radius;

        int threatCount = 0;
        NPC nearest1 = null;
        float distSq1 = float.MaxValue;
        NPC nearest2 = null;
        float distSq2 = float.MaxValue;
        NPC nearest3 = null;
        float distSq3 = float.MaxValue;

        foreach (NPC candidate in Main.ActiveNPCs)
        {
            if (!FerKalton.IsValidNonBossTarget(candidate))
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

        int totalKaltons = 0;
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

            totalKaltons++;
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

        hasThreatOrKalton = threatCount > 0 || totalKaltons > 0;

        // Skill 3: Grand Encore auto-activation
        if (encoreTimer <= 0 && encoreCooldown <= 0
            && (threatCount >= 3 || (NPC.life < NPC.lifeMax * 0.7f && threatCount >= 1)))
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
                FireEncoreSparkleAt(nearest1.Center);
            }

            if (nearest2 is not null)
            {
                FireEncoreSparkleAt(nearest2.Center);
            }

            if (idleKaltons >= 2 && encoreShotCount % 2 == 0 && preferredDetonateKalton is not null)
            {
                FireEncoreSparkleAt(preferredDetonateKalton.Center);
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

    private bool HasClientDomainActivity()
    {
        int kaltonType = ModContent.ProjectileType<FerKalton>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == kaltonType && proj.ModProjectile is FerKalton kalton && kalton.OwnerFerWhoAmI == NPC.whoAmI)
            {
                return true;
            }
        }

        float radiusSq = CurrentDomainRadius * CurrentDomainRadius;
        foreach (NPC candidate in Main.ActiveNPCs)
        {
            if (FerKalton.IsValidNonBossTarget(candidate) && Vector2.DistanceSquared(NPC.Center, candidate.Center) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateClientVisualState(bool hasActiveDomainActivity)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && encoreTimer > 1)
        {
            encoreTimer--;
        }

        if (pokeShakeTimer > 0)
        {
            pokeShakeTimer--;
        }

        if (transferBeamTimer > 0)
        {
            transferBeamTimer--;
        }

        if (retreatEnterAnimTimer > 0)
        {
            retreatEnterAnimTimer--;
        }

        if (retreatExitAnimTimer > 0)
        {
            retreatExitAnimTimer--;
        }

        bool encoreActive = encoreTimer > 0 && !IsRetreating && !NPC.IsShimmerVariant;
        if (encoreActive && !wasEncoreActiveClient)
        {
            string shoutKey = Main.rand.NextBool()
                ? "Mods.FracturedRefrain.NPCs.Fer.Dialogue.EncoreShout_1"
                : "Mods.FracturedRefrain.NPCs.Fer.Dialogue.EncoreShout_2";

            CombatText.NewText(
                new Rectangle((int)NPC.position.X, (int)NPC.position.Y - 14, NPC.width, NPC.height),
                new Color(128, 240, 224),
                Language.GetTextValue(shoutKey),
                dramatic: true);

            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.72f, Pitch = 0.22f }, NPC.Center);
            SpawnEncoreBurstDust();
        }
        wasEncoreActiveClient = encoreActive;

        if (!clientStateInitialized)
        {
            prevClientRetreatState = retreatState;
            if (retreatState != 0)
            {
                lastRetreatKind = retreatState;
            }
            prevClientEncoreTimer = encoreTimer;
            visualDomainRadius = CurrentDomainRadius;
            _encoreVisualBlend = encoreActive ? 1f : 0f;
            clientStateInitialized = true;
        }
        else
        {
            if (prevClientEncoreTimer <= 0 && encoreTimer > 0 && !IsRetreating && !NPC.IsShimmerVariant)
            {
                encoreWaveProgress = 0f;
            }
            prevClientEncoreTimer = encoreTimer;

            if (retreatState != prevClientRetreatState)
            {
                if (prevClientRetreatState == 0 && retreatState != 0)
                {
                    retreatEnterAnimTimer = 26;
                    retreatExitAnimTimer = 0;
                    lastRetreatKind = retreatState;
                    SpawnRetreatTransitionVisuals(emerging: false, retreatState);
                }
                else if (prevClientRetreatState != 0 && retreatState == 0)
                {
                    retreatExitAnimTimer = 18;
                    retreatEnterAnimTimer = 0;
                    SpawnRetreatTransitionVisuals(emerging: true, lastRetreatKind);
                }
                else if (retreatState != 0)
                {
                    lastRetreatKind = retreatState;
                }

                prevClientRetreatState = retreatState;
            }
        }

        if (encoreWaveProgress < 1f)
        {
            encoreWaveProgress = Math.Min(1f, encoreWaveProgress + 0.032f);
        }

        visualDomainRadius = MathHelper.Lerp(visualDomainRadius, CurrentDomainRadius, 0.08f);
        _encoreVisualBlend = MathHelper.Lerp(_encoreVisualBlend, encoreActive ? 1f : 0f, 0.06f);

        if (IsRetreating || NPC.IsShimmerVariant)
        {
            clientDomainActive = false;
            domainAlpha = MathHelper.Lerp(domainAlpha, 0f, 0.12f);
            return;
        }

        bool domainShouldShow = hasActiveDomainActivity || encoreTimer > 0;
        clientDomainActive = domainShouldShow;
        float targetAlpha = domainShouldShow ? 1f : 0f;
        domainAlpha = MathHelper.Lerp(domainAlpha, targetAlpha, targetAlpha > domainAlpha ? 0.06f : 0.04f);

        if (domainAlpha > 0.25f)
        {
            int chance = encoreTimer > 0 ? 4 : 11;
            if (Main.rand.NextBool(chance))
            {
                float radius = visualDomainRadius * MathF.Sqrt(Main.rand.NextFloat());
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 pos = NPC.Center + angle.ToRotationVector2() * radius;
                int dustType = (encoreTimer > 0 && Main.rand.NextBool(2)) || Main.rand.NextBool(4)
                    ? DustID.Enchanted_Gold
                    : DustID.DungeonSpirit;
                Dust dust = Dust.NewDustPerfect(
                    pos,
                    dustType,
                    new Vector2(Main.rand.NextFloat(-0.25f, 0.25f), Main.rand.NextFloat(-0.75f, -0.2f)),
                    115,
                    default,
                    Main.rand.NextFloat(0.65f, 0.98f));
                dust.noGravity = true;
            }
        }
    }

    private void SpawnEncoreBurstDust()
    {
        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            float angle = MathHelper.TwoPi * i / count;
            Vector2 dir = angle.ToRotationVector2();
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Dust dust = Dust.NewDustPerfect(
                NPC.Center + dir * 16f,
                dustType,
                dir * Main.rand.NextFloat(3.4f, 5.8f),
                75,
                default,
                Main.rand.NextFloat(1.0f, 1.38f));
            dust.noGravity = true;
        }
    }

    private void SpawnRetreatTransitionVisuals(bool emerging, byte retreatKind)
    {
        bool isQuilt = retreatKind == 2;
        Vector2 footCenter = NPC.Bottom + new Vector2(0f, -6f);

        if (!emerging)
        {
            const int enterCount = 16;
            for (int i = 0; i < enterCount; i++)
            {
                float angle = MathHelper.TwoPi * i / enterCount + Main.rand.NextFloat(-0.15f, 0.15f);
                Vector2 dir = angle.ToRotationVector2();
                int dustType;
                if (isQuilt)
                {
                    dustType = (i % 3) switch
                    {
                        0 => DustID.ShimmerSpark,
                        1 => DustID.Cloud,
                        _ => DustID.PurpleCrystalShard
                    };
                }
                else
                {
                    dustType = (i % 3) switch
                    {
                        0 => DustID.DungeonSpirit,
                        1 => DustID.Enchanted_Gold,
                        _ => DustID.Confetti_Blue
                    };
                }

                Vector2 vel = new Vector2(dir.X * Main.rand.NextFloat(1.4f, 2.8f), dir.Y * 0.65f - Main.rand.NextFloat(0.6f, 1.8f));
                Dust dust = Dust.NewDustPerfect(
                    footCenter + dir * Main.rand.NextFloat(4f, 14f),
                    dustType,
                    vel,
                    isQuilt ? 80 : 90,
                    default,
                    Main.rand.NextFloat(0.85f, 1.25f));
                dust.noGravity = isQuilt || dustType != DustID.Confetti_Blue;
            }

            SoundStyle enterSound = isQuilt
                ? SoundID.Item25 with { Volume = 0.54f, Pitch = 0.60f }
                : SoundID.Item25 with { Volume = 0.58f, Pitch = 0.42f };
            SoundEngine.PlaySound(enterSound, NPC.Center);
            return;
        }

        const int exitCount = 22;
        for (int i = 0; i < exitCount; i++)
        {
            float angle = MathHelper.TwoPi * i / exitCount + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 dir = angle.ToRotationVector2();
            int dustType;
            if (isQuilt)
            {
                dustType = (i % 3) switch
                {
                    0 => DustID.ShimmerSpark,
                    1 => DustID.Cloud,
                    _ => DustID.Enchanted_Pink
                };
            }
            else
            {
                dustType = (i % 4) switch
                {
                    0 => DustID.DungeonSpirit,
                    1 => DustID.Enchanted_Gold,
                    2 => DustID.Confetti_Blue,
                    _ => DustID.Confetti_Yellow
                };
            }

            Vector2 vel = dir * Main.rand.NextFloat(2.2f, 4.4f) + new Vector2(0f, -1.5f);
            Dust dust = Dust.NewDustPerfect(
                NPC.Center + Main.rand.NextVector2Circular(10f, 10f),
                dustType,
                vel,
                80,
                default,
                Main.rand.NextFloat(0.9f, 1.3f));
            dust.noGravity = isQuilt || (dustType != DustID.Confetti_Blue && dustType != DustID.Confetti_Yellow);
        }

        SoundStyle exitSound = isQuilt
            ? SoundID.Item25 with { Volume = 0.60f, Pitch = 0.45f }
            : SoundID.Item25 with { Volume = 0.64f, Pitch = 0.28f };
        SoundEngine.PlaySound(exitSound, NPC.Center);
    }

    private void FireEncoreSparkleAt(Vector2 targetPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        Vector2 spawnPos = NPC.Center + new Vector2(0f, -6f);
        Vector2 dir = (targetPos - spawnPos).SafeNormalize(Vector2.UnitX * NPC.direction);
        Vector2 velocity = dir * 14.5f + new Vector2(0f, -1.1f);

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            velocity,
            ModContent.ProjectileType<FerSparkleTrick>(),
            195,
            5.5f,
            Main.myPlayer,
            ai0: 1f,
            ai1: NPC.whoAmI + 1);
    }

    public void TrySpawnOrStackKaltonFromKill(Vector2 killPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsRetreating || NPC.IsShimmerVariant || killKaltonCooldown > 0)
        {
            return;
        }

        killKaltonCooldown = KillKaltonCooldownTicks;
        SpawnOrStackKalton(killPos, excludeProjWhoAmI: -1);
    }

    public void TryRespawnKaltonNear(Vector2 nearPos, int excludeProjWhoAmI)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsRetreating || NPC.IsShimmerVariant)
        {
            return;
        }

        Vector2 spawnPos = nearPos + Main.rand.NextVector2Circular(24f, 24f);
        SpawnOrStackKalton(spawnPos, excludeProjWhoAmI);
    }

    private void SpawnOrStackKalton(Vector2 preferredPos, int excludeProjWhoAmI)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsRetreating || NPC.IsShimmerVariant)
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
                145,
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

    private static bool AnyActiveBoss()
    {
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type])
            {
                return true;
            }
        }

        return false;
    }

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

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !FerTownRespawnSystem.UnlockedFerSpawn)
        {
            FerTownRespawnSystem.UnlockedFerSpawn = true;
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.WorldData);
            }
        }
    }

    public override bool CanTownNPCSpawn(int numTownNPCs)
    {
        if (FerTownRespawnSystem.UnlockedFerSpawn)
        {
            return true;
        }

        if (NPC.downedSlimeKing || NPC.downedBoss1 || numTownNPCs >= 3)
        {
            return true;
        }

        int refrainBladeType = ModContent.ItemType<RefrainBlade>();
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.inventory.Any(item => !item.IsAir && item.type == refrainBladeType))
            {
                return true;
            }
        }

        return false;
    }

    public override ITownNPCProfile TownNPCProfile() => npcProfile;

    public override List<string> SetNPCNameList()
    {
        return new List<string>
        {
            Language.GetTextValue("Mods.FracturedRefrain.NPCs.Fer.GivenName")
        };
    }

    public override bool CanGoToStatue(bool toKingStatue) => !toKingStatue;

    public override bool ModifyDeathMessage(ref NetworkText customText, ref Color color)
    {
        if (NPC.IsShimmerVariant)
        {
            customText = NetworkText.FromKey(this.GetLocalizationKey("DeathMessageAlt"), NPC.GetFullNetName());
            color = new Color(185, 205, 225);
        }

        return true;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return true;
        }

        if (IsRetreating)
        {
            DrawRetreatCover(spriteBatch, screenPos, drawColor);
            return false;
        }

        if (!NPC.IsShimmerVariant && domainAlpha > 0.02f)
        {
            DrawStarlightDomain(spriteBatch, screenPos);
        }

        if (transferBeamTimer > 0)
        {
            DrawTransferBeam(spriteBatch, screenPos);
        }

        return true;
    }

    private void DrawRetreatCover(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        bool isQuilt = retreatState == 2;
        Asset<Texture2D> coverAsset = isQuilt ? quiltTexture : suitcaseTexture;
        if (!ModVfxAssets.TryGet(coverAsset, out Texture2D texture))
        {
            return;
        }

        Vector2 bottomCenter = new Vector2(NPC.Center.X, NPC.Bottom.Y + NPC.gfxOffY) - screenPos;
        Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height);
        Vector2 mouthPos = bottomCenter + new Vector2(0f, -texture.Height * 0.62f);

        Color primaryColor = isQuilt ? new Color(196, 148, 255, 0) : new Color(56, 206, 196, 0);
        Color accentColor = isQuilt ? new Color(148, 224, 255, 0) : new Color(246, 212, 126, 0);

        float scaleX = 1f;
        float scaleY = 1f;
        float rotation = 0f;

        bool playingEnter = retreatEnterAnimTimer > 0;
        float p = playingEnter ? 1f - retreatEnterAnimTimer / 26f : 1f;

        if (playingEnter)
        {
            if (p < 0.55f)
            {
                float enterFrac = MathHelper.Clamp(p / 0.55f, 0f, 1f);
                float popScale = MathHelper.Lerp(0.15f, 1f, EaseOutBack(enterFrac));
                scaleX = popScale;
                scaleY = popScale;
            }
            else
            {
                float settleFrac = MathHelper.Clamp((p - 0.55f) / 0.45f, 0f, 1f);
                if (settleFrac < 0.35f)
                {
                    float t = settleFrac / 0.35f;
                    float squash = MathF.Sin(t * MathHelper.PiOver2);
                    scaleX = MathHelper.Lerp(1f, 1.22f, squash);
                    scaleY = MathHelper.Lerp(1f, 0.78f, squash);
                }
                else
                {
                    float t = (settleFrac - 0.35f) / 0.65f;
                    float rebound = MathF.Cos(t * MathHelper.Pi * 1.5f) * (1f - t);
                    scaleX = 1f + 0.22f * rebound;
                    scaleY = 1f - 0.22f * rebound;
                }
            }
        }

        if (pokeShakeTimer > 0)
        {
            float progress = pokeShakeTimer / 22f;
            float wobble = MathF.Sin(progress * MathF.PI * 4f) * progress;
            scaleX *= 1f + wobble * 0.14f;
            scaleY *= 1f - wobble * 0.12f;
            rotation += wobble * 0.11f;
        }

        spriteBatch.Draw(
            texture,
            bottomCenter,
            null,
            NPC.GetAlpha(drawColor),
            rotation,
            origin,
            new Vector2(scaleX, scaleY) * NPC.scale,
            SpriteEffects.None,
            0f);

        if (!playingEnter)
        {
            return;
        }

        if (p < 0.55f)
        {
            float enterFrac = MathHelper.Clamp(p / 0.55f, 0f, 1f);

            if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
            {
                float bloomScale = MathHelper.Lerp(0.46f, 0.12f, enterFrac);
                float bloomAlpha = (0.36f + 0.24f * MathF.Sin(enterFrac * MathHelper.Pi)) * (1f - enterFrac * 0.25f);
                spriteBatch.Draw(
                    bloomTex,
                    mouthPos,
                    null,
                    primaryColor * bloomAlpha,
                    0f,
                    bloomTex.Size() * 0.5f,
                    bloomScale,
                    SpriteEffects.None,
                    0f);
            }

            if (ModVfxAssets.TryGet(ModVfxAssets.MagicVortex, out Texture2D vortexTex))
            {
                Vector2 vortexOrigin = vortexTex.Size() * 0.5f;
                float vortexAlpha = (0.45f + 0.45f * MathF.Sin(enterFrac * MathHelper.Pi)) * (1f - enterFrac * 0.2f);
                float outerRot = enterFrac * MathHelper.TwoPi * 2.2f;
                float innerRot = -enterFrac * MathHelper.TwoPi * 2.8f + 0.6f;
                float outerScale = MathHelper.Lerp(0.54f, 0.09f, enterFrac);
                float innerScale = MathHelper.Lerp(0.38f, 0.06f, enterFrac);

                spriteBatch.Draw(
                    vortexTex,
                    mouthPos,
                    null,
                    primaryColor * vortexAlpha,
                    outerRot,
                    vortexOrigin,
                    outerScale,
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    vortexTex,
                    mouthPos,
                    null,
                    accentColor * (vortexAlpha * 0.85f),
                    innerRot,
                    vortexOrigin,
                    innerScale,
                    SpriteEffects.FlipHorizontally,
                    0f);
            }

            // Shrinking & spinning starlight afterimage of Fer diving into the container
            Asset<Texture2D> npcAsset = npcProfile?.GetTextureNPCShouldUse(NPC);
            if (!ModVfxAssets.TryGet(npcAsset, out Texture2D npcTex))
            {
                ModVfxAssets.TryGet(TextureAssets.Npc[Type], out npcTex);
            }

            if (npcTex is not null)
            {
                Rectangle srcRect = NPC.frame.Width > 0 && NPC.frame.Height > 0
                    ? NPC.frame
                    : new Rectangle(0, 0, npcTex.Width, npcTex.Height / Math.Max(1, Main.npcFrameCount[Type]));
                Vector2 npcOrigin = srcRect.Size() * 0.5f;
                SpriteEffects npcEffects = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                Vector2 startPos = mouthPos + new Vector2(0f, -34f);
                Vector2 ghostPos = Vector2.Lerp(startPos, mouthPos, enterFrac * enterFrac);
                float ghostScale = MathHelper.Lerp(1.0f, 0.15f, enterFrac) * NPC.scale;
                float spinDir = NPC.spriteDirection == 1 ? 1f : -1f;
                float ghostRot = spinDir * enterFrac * enterFrac * MathHelper.TwoPi * 1.45f;
                float ghostAlpha = 0.82f * (1f - enterFrac * 0.55f);

                Color tintBase = Color.Lerp(Color.White, new Color(primaryColor.R, primaryColor.G, primaryColor.B, 255), 0.38f) * ghostAlpha;
                spriteBatch.Draw(npcTex, ghostPos, srcRect, tintBase, ghostRot, npcOrigin, ghostScale, npcEffects, 0f);

                Color additiveSheen = primaryColor * (0.58f * (1f - enterFrac * 0.3f));
                spriteBatch.Draw(npcTex, ghostPos, srcRect, additiveSheen, ghostRot, npcOrigin, ghostScale * 1.06f, npcEffects, 0f);
            }
        }
        else
        {
            float settleFrac = MathHelper.Clamp((p - 0.55f) / 0.45f, 0f, 1f);
            float burstEase = 1f - MathF.Pow(1f - settleFrac, 3f);
            float burstFade = 1f - settleFrac;

            if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
            {
                Vector2 shockOrigin = shockTex.Size() * 0.5f;
                float shockScale = MathHelper.Lerp(0.10f, 0.58f, burstEase);
                spriteBatch.Draw(
                    shockTex,
                    mouthPos,
                    null,
                    primaryColor * (0.82f * burstFade),
                    0f,
                    shockOrigin,
                    shockScale,
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    shockTex,
                    mouthPos,
                    null,
                    accentColor * (0.58f * burstFade),
                    0f,
                    shockOrigin,
                    shockScale * 0.82f,
                    SpriteEffects.None,
                    0f);
            }

            if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
            {
                Vector2 starOrigin = star8Tex.Size() * 0.5f;
                float starScale = MathHelper.Lerp(0.42f, 0.14f, settleFrac);
                float starRot = settleFrac * 0.85f;
                spriteBatch.Draw(
                    star8Tex,
                    mouthPos,
                    null,
                    accentColor * (0.88f * burstFade),
                    starRot,
                    starOrigin,
                    starScale,
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    star8Tex,
                    mouthPos,
                    null,
                    new Color(246, 250, 255, 0) * (0.92f * burstFade),
                    -starRot * 0.5f,
                    starOrigin,
                    starScale * 0.65f,
                    SpriteEffects.None,
                    0f);
            }
        }
    }

    private void DrawRetreatExitEffect(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        Vector2 center = NPC.Center - screenPos;
        bool isQuilt = lastRetreatKind == 2;
        Color primaryColor = isQuilt ? new Color(196, 148, 255, 0) : new Color(56, 206, 196, 0);
        Color accentColor = isQuilt ? new Color(148, 224, 255, 0) : new Color(246, 212, 126, 0);

        float q = 1f - retreatExitAnimTimer / 18f;
        float ease = 1f - MathF.Pow(1f - q, 3f);
        float fade = 1f - q;

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            spriteBatch.Draw(
                bloomTex,
                center,
                null,
                primaryColor * (0.45f * fade),
                0f,
                bloomTex.Size() * 0.5f,
                MathHelper.Lerp(0.55f, 0.22f, ease),
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float ringScale = MathHelper.Lerp(0.14f, 0.72f, ease);
            spriteBatch.Draw(
                shockTex,
                center,
                null,
                primaryColor * (0.82f * fade),
                0f,
                shockOrigin,
                ringScale,
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                shockTex,
                center,
                null,
                accentColor * (0.65f * fade),
                0f,
                shockOrigin,
                ringScale * 0.80f,
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.MagicVortex, out Texture2D vortexTex))
        {
            Vector2 vortexOrigin = vortexTex.Size() * 0.5f;
            float vortexScale = MathHelper.Lerp(0.24f, 0.56f, ease);
            spriteBatch.Draw(
                vortexTex,
                center,
                null,
                primaryColor * (0.68f * fade),
                q * MathHelper.TwoPi * 1.4f,
                vortexOrigin,
                vortexScale,
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare8Pt, out Texture2D star8Tex))
        {
            Vector2 starOrigin = star8Tex.Size() * 0.5f;
            float starScale = MathHelper.Lerp(0.48f, 0.16f, q);
            float rot = q * 0.9f;
            spriteBatch.Draw(
                star8Tex,
                center,
                null,
                accentColor * (0.90f * fade),
                rot,
                starOrigin,
                starScale,
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                star8Tex,
                center,
                null,
                new Color(246, 250, 255, 0) * (0.95f * fade),
                -rot * 0.6f,
                starOrigin,
                starScale * 0.62f,
                SpriteEffects.None,
                0f);
        }
    }

    private void DrawStarlightDomain(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        Vector2 center = NPC.Center - screenPos;
        float r = visualDomainRadius;
        float time = (float)Main.GameUpdateCount;
        bool encore = encoreTimer > 0;
        float encoreBlend = Math.Clamp(_encoreVisualBlend, 0f, 1f);
        float alpha = domainAlpha;

        Color outerCyanSilk = new Color(70, 200, 245, 0);
        Color innerGoldSilk = new Color(255, 232, 140, 0);
        Color outerTeal = new Color(62, 218, 206, 0);
        Color goldColor = new Color(248, 214, 126, 0);
        Color starWhiteColor = new Color(244, 248, 255, 0);

        // Layer 1: Zero-haze silky gold-cyan stardust boundary ring with soft underground fade
        int segs = encore ? 132 : 96;
        float stepAng = MathHelper.TwoPi / segs;

        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beamTex))
        {
            Rectangle beamSlice = new(32, 0, Math.Max(1, beamTex.Width - 64), beamTex.Height);
            Vector2 beamOrigin = new(0f, beamSlice.Height * 0.5f);
            float outerScaleY = MathHelper.Lerp(0.22f, 0.28f, encoreBlend);
            float innerScaleY = MathHelper.Lerp(0.10f, 0.13f, encoreBlend);
            float outerAlphaBase = MathHelper.Lerp(0.24f, 0.36f, encoreBlend) * alpha;
            float innerAlphaBase = MathHelper.Lerp(0.36f, 0.56f, encoreBlend) * alpha;

            for (int i = 0; i < segs; i++)
            {
                float ang0 = i * stepAng;
                float ang1 = (i + 1) * stepAng;
                float wobble0 = 1f + 0.014f * MathF.Sin(ang0 * 5f + time * 0.025f);
                float wobble1 = 1f + 0.014f * MathF.Sin(ang1 * 5f + time * 0.025f);

                Vector2 p0 = center + ang0.ToRotationVector2() * (r * wobble0);
                Vector2 p1 = center + ang1.ToRotationVector2() * (r * wobble1);
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.1f)
                {
                    continue;
                }

                float segRot = diff.ToRotation();
                float midAng = ang0 + stepAng * 0.5f;
                float midWobble = 0.5f * (wobble0 + wobble1);
                float segWorldY = NPC.Center.Y + MathF.Sin(midAng) * r * midWobble;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - segWorldY) / 76f, 0.10f, 1f);
                float shimmer = 0.55f + 0.45f * MathF.Sin(midAng * 7f - time * 0.04f);

                float scaleX = (segLen + 0.6f) / beamSlice.Width;
                float fadeFactor = shimmer * groundFade;

                spriteBatch.Draw(
                    beamTex,
                    p0,
                    beamSlice,
                    outerCyanSilk * (outerAlphaBase * fadeFactor),
                    segRot,
                    beamOrigin,
                    new Vector2(scaleX, outerScaleY),
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    beamTex,
                    p0,
                    beamSlice,
                    innerGoldSilk * (innerAlphaBase * fadeFactor),
                    segRot,
                    beamOrigin,
                    new Vector2(scaleX, innerScaleY),
                    SpriteEffects.None,
                    0f);
            }
        }
        else if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;
            float outerScaleY = MathHelper.Lerp(8f, 11f, encoreBlend) / bloomTex.Height;
            float innerScaleY = MathHelper.Lerp(3.5f, 4.8f, encoreBlend) / bloomTex.Height;
            float outerAlphaBase = MathHelper.Lerp(0.24f, 0.36f, encoreBlend) * alpha;
            float innerAlphaBase = MathHelper.Lerp(0.36f, 0.56f, encoreBlend) * alpha;

            for (int i = 0; i < segs; i++)
            {
                float ang0 = i * stepAng;
                float ang1 = (i + 1) * stepAng;
                float wobble0 = 1f + 0.014f * MathF.Sin(ang0 * 5f + time * 0.025f);
                float wobble1 = 1f + 0.014f * MathF.Sin(ang1 * 5f + time * 0.025f);

                Vector2 p0 = center + ang0.ToRotationVector2() * (r * wobble0);
                Vector2 p1 = center + ang1.ToRotationVector2() * (r * wobble1);
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.1f)
                {
                    continue;
                }

                Vector2 midPos = (p0 + p1) * 0.5f;
                float segRot = diff.ToRotation();
                float midAng = ang0 + stepAng * 0.5f;
                float midWobble = 0.5f * (wobble0 + wobble1);
                float segWorldY = NPC.Center.Y + MathF.Sin(midAng) * r * midWobble;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - segWorldY) / 76f, 0.10f, 1f);
                float shimmer = 0.55f + 0.45f * MathF.Sin(midAng * 7f - time * 0.04f);

                float scaleX = (segLen * 1.45f) / bloomTex.Width;
                float fadeFactor = shimmer * groundFade;

                spriteBatch.Draw(
                    bloomTex,
                    midPos,
                    null,
                    outerCyanSilk * (outerAlphaBase * fadeFactor),
                    segRot,
                    bloomOrigin,
                    new Vector2(scaleX, outerScaleY),
                    SpriteEffects.None,
                    0f);

                spriteBatch.Draw(
                    bloomTex,
                    midPos,
                    null,
                    innerGoldSilk * (innerAlphaBase * fadeFactor),
                    segRot,
                    bloomOrigin,
                    new Vector2(scaleX, innerScaleY),
                    SpriteEffects.None,
                    0f);
            }
        }

        // Layer 2: Breathing 4-pt starlight motes biased above ground (24 normal / 42 Encore)
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star4Tex))
        {
            Vector2 starOrigin = star4Tex.Size() * 0.5f;
            int starCount = encore ? 42 : 24;
            for (int i = 0; i < starCount; i++)
            {
                float baseAngle = i * 2.399963f;
                float radialFrac = 0.18f + 0.76f * MathF.Sqrt((i + 0.5f) / starCount);
                float orbitSpeed = 0.0004f + ((i * 37) % 13) * 0.00006f;
                float angle = baseAngle + time * orbitSpeed;
                Vector2 localOffset = angle.ToRotationVector2() * (r * radialFrac);
                if (localOffset.Y > r * 0.18f)
                {
                    localOffset.Y *= 0.45f;
                }

                Vector2 starPos = center + localOffset;
                float starWorldY = NPC.Center.Y + localOffset.Y;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - starWorldY) / 76f, 0.10f, 1f);

                float twinkleSpeed = 0.018f + ((i * 53) % 11) * 0.0025f;
                float phase = i * 1.6180339f;
                float twinkle = 0.5f + 0.5f * MathF.Sin(time * twinkleSpeed * 2.2f + phase);
                float starScale = MathHelper.Lerp(0.06f, 0.22f, twinkle * twinkle);
                float starAlpha = (0.24f + 0.66f * twinkle) * groundFade * alpha;

                Color starColor = (i % 3) switch
                {
                    0 => outerTeal,
                    1 => starWhiteColor,
                    _ => goldColor
                };

                spriteBatch.Draw(
                    star4Tex,
                    starPos,
                    null,
                    starColor * starAlpha,
                    (i % 2 == 0 ? 1f : -1f) * time * 0.0025f + phase,
                    starOrigin,
                    starScale,
                    SpriteEffects.None,
                    0f);
            }
        }

        // Layer 3: Smooth meteor streaks gliding inside domain (2 normal / 4 Encore)
        if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D meteorTex))
        {
            Vector2 meteorOrigin = meteorTex.Size() * 0.5f;
            int meteorCount = encore ? 4 : 2;
            float maxMeteorRadiusSq = r * r * 0.90f * 0.90f;
            const uint activeTicks = 28u;
            for (int m = 0; m < meteorCount; m++)
            {
                uint period = (uint)(96 + m * 11);
                uint rawTick = Main.GameUpdateCount + (uint)(m * 43);
                uint cycleIndex = rawTick / period;
                uint cycleTick = rawTick % period;
                if (cycleTick >= activeTicks)
                {
                    continue;
                }

                float progress = cycleTick / (float)activeTicks;
                uint seed = cycleIndex * 31u + (uint)m * 97u + 17u;
                float h1 = Hash01(seed);
                float h2 = Hash01(seed ^ 0x9E3779B9u);
                float h3 = Hash01(seed + 131u);

                float velAngle = MathHelper.Pi * (0.18f + 0.64f * h1);
                if (h3 > 0.5f)
                {
                    velAngle += MathHelper.Pi;
                }

                Vector2 dir = velAngle.ToRotationVector2();
                Vector2 perp = new Vector2(-dir.Y, dir.X);

                float chordOffset = MathHelper.Lerp(-0.66f * r, 0.66f * r, h2);
                float halfChord = MathF.Sqrt(Math.Max(0f, r * r * 0.84f * 0.84f - chordOffset * chordOffset));
                if (halfChord < 40f)
                {
                    continue;
                }

                float headDist = MathHelper.Lerp(-halfChord, halfChord, progress);
                Vector2 localPos = perp * chordOffset + dir * headDist;
                if (localPos.LengthSquared() > maxMeteorRadiusSq)
                {
                    continue;
                }

                Vector2 drawPos = center + localPos;
                float meteorWorldY = NPC.Center.Y + localPos.Y;
                float groundFade = MathHelper.Clamp((NPC.Bottom.Y + 48f - meteorWorldY) / 76f, 0.12f, 1f);

                float envelope = MathF.Sin(progress * MathHelper.Pi);
                Color meteorColor = (m % 2 == 0 || !encore) ? outerTeal : goldColor;
                Vector2 meteorScale = new Vector2(0.36f, 0.24f) * (0.75f + 0.25f * envelope);

                spriteBatch.Draw(
                    meteorTex,
                    drawPos,
                    null,
                    meteorColor * (0.85f * envelope * groundFade * alpha),
                    velAngle,
                    meteorOrigin,
                    meteorScale,
                    SpriteEffects.None,
                    0f);
            }
        }

        // Layer 4: Encore activation shockwave rings
        if (encoreWaveProgress < 1f && ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            Vector2 shockOrigin = shockTex.Size() * 0.5f;
            float p = encoreWaveProgress;
            float ease = 1f - MathF.Pow(1f - p, 3f);
            float maxScale = (EncoreDomainRadius * 2f) / 256f;
            float waveScale = MathHelper.Lerp(0.2f, maxScale, ease);
            float fade = (1f - p) * (1f - p * 0.3f);

            spriteBatch.Draw(
                shockTex,
                center,
                null,
                outerTeal * (0.75f * fade),
                0f,
                shockOrigin,
                waveScale,
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                shockTex,
                center,
                null,
                goldColor * (0.65f * fade),
                0f,
                shockOrigin,
                waveScale * 0.94f,
                SpriteEffects.None,
                0f);
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private static float Hash01(uint seed)
    {
        uint x = seed;
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    private void DrawTransferBeam(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        Vector2 start = NPC.Center - screenPos;
        Vector2 end = transferBeamTarget - screenPos;
        Vector2 diff = end - start;
        float length = diff.Length();
        if (length < 4f)
        {
            return;
        }

        float alpha = transferBeamTimer / 18f;
        float rotation = diff.ToRotation();
        Color tealColor = new Color(54, 198, 188, 0);
        Color goldColor = new Color(248, 214, 126, 0);

        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beamTex))
        {
            Vector2 beamOrigin = new Vector2(0f, beamTex.Height * 0.5f);
            float lengthScale = length / beamTex.Width;

            spriteBatch.Draw(
                beamTex,
                start,
                null,
                tealColor * (0.72f * alpha),
                rotation,
                beamOrigin,
                new Vector2(lengthScale, 0.42f * (0.6f + 0.4f * alpha)),
                SpriteEffects.None,
                0f);

            spriteBatch.Draw(
                beamTex,
                start,
                null,
                goldColor * (0.88f * alpha),
                rotation,
                beamOrigin,
                new Vector2(lengthScale, 0.20f * alpha),
                SpriteEffects.None,
                0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
        {
            Vector2 bloomOrigin = bloomTex.Size() * 0.5f;
            float bloomScale = 0.16f + 0.06f * alpha;
            spriteBatch.Draw(bloomTex, start, null, tealColor * (0.50f * alpha), 0f, bloomOrigin, bloomScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(bloomTex, end, null, goldColor * (0.55f * alpha), 0f, bloomOrigin, bloomScale, SpriteEffects.None, 0f);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D starTex))
        {
            Vector2 starOrigin = starTex.Size() * 0.5f;
            float starScale = 0.14f + 0.08f * alpha;
            float starRot = (1f - alpha) * 0.8f;
            spriteBatch.Draw(starTex, start, null, tealColor * (0.85f * alpha), starRot, starOrigin, starScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(starTex, end, null, goldColor * (0.90f * alpha), -starRot, starOrigin, starScale, SpriteEffects.None, 0f);
        }
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        if (!IsRetreating && retreatExitAnimTimer > 0)
        {
            DrawRetreatExitEffect(spriteBatch, screenPos);
        }

        if (NPC.IsShimmerVariant || IsRetreating)
        {
            return;
        }

        if (barnabyTexture is null || !barnabyTexture.IsLoaded)
        {
            return;
        }

        Texture2D texture = barnabyTexture.Value;
        // Terraria TownNPC base sprite faces left: spriteDirection == 1 means flipped to face right.
        bool facingRight = NPC.spriteDirection == 1;
        SpriteEffects effects = facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        float targetOffsetX = facingRight ? -20f : 20f;
        if (!barnabyOffsetInitialized)
        {
            barnabyOffsetX = targetOffsetX;
            barnabyOffsetInitialized = true;
        }
        else
        {
            barnabyOffsetX = MathHelper.Lerp(barnabyOffsetX, targetOffsetX, 0.14f);
        }

        float bobY = MathF.Sin((float)Main.GameUpdateCount * 0.06f + NPC.whoAmI * 1.7f) * 3f;
        Vector2 drawPos = NPC.Center + new Vector2(barnabyOffsetX, -14f + bobY + NPC.gfxOffY) - screenPos;
        Vector2 origin = texture.Size() * 0.5f;

        spriteBatch.Draw(texture, drawPos, null, NPC.GetAlpha(drawColor), 0f, origin, NPC.scale, effects, 0f);
    }

    public override string GetChat()
    {
        const string prefix = "Mods.FracturedRefrain.NPCs.Fer.Dialogue.";

        if (IsRetreating)
        {
            if (Main.netMode != NetmodeID.Server)
            {
                pokeShakeTimer = 22;
                SoundStyle pokeSound = retreatState == 2
                    ? SoundID.Grass with { Volume = 0.55f, Pitch = 0.25f }
                    : SoundID.Dig with { Volume = 0.5f, Pitch = 0.22f };
                SoundEngine.PlaySound(pokeSound, NPC.Center);
            }

            if (retreatState == 2)
            {
                return Main.rand.NextBool()
                    ? Language.GetTextValue(prefix + "RetreatShimmer_1")
                    : Language.GetTextValue(prefix + "RetreatShimmer_2");
            }

            return Main.rand.NextBool()
                ? Language.GetTextValue(prefix + "RetreatNormal_1")
                : Language.GetTextValue(prefix + "RetreatNormal_2");
        }

        // M4: Shimmer form uses an exclusive 5-line pool where Barnaby never speaks.
        if (NPC.IsShimmerVariant)
        {
            WeightedRandom<string> shimmerChat = new();
            shimmerChat.Add(Language.GetTextValue(prefix + "Shimmer_1"));
            shimmerChat.Add(Language.GetTextValue(prefix + "Shimmer_2"));
            shimmerChat.Add(Language.GetTextValue(prefix + "Shimmer_3"));
            shimmerChat.Add(Language.GetTextValue(prefix + "Shimmer_4"));
            shimmerChat.Add(Language.GetTextValue(prefix + "Shimmer_5"));
            return shimmerChat;
        }

        if (Main.netMode != NetmodeID.Server && CanReactToJug && HoldingFullJug(Main.LocalPlayer))
            return JugGreeting();

        // Track rapid clicks for local pacing
        uint now = Main.GameUpdateCount;
        if (now - lastChatTick <= 360u)
        {
            rapidChatCount++;
        }
        else
        {
            rapidChatCount = 1;
        }
        lastChatTick = now;

        // M2: First meeting in this local session
        if (!hasGreetedLocally)
        {
            hasGreetedLocally = true;
            return Main.rand.NextBool()
                ? Language.GetTextValue(prefix + "FirstMeet_1")
                : Language.GetTextValue(prefix + "FirstMeet_2");
        }

        // M2: Rapid pestering triggers annoyed lines
        if (rapidChatCount >= 4 && Main.rand.NextBool(3, 4))
        {
            return Main.rand.NextBool()
                ? Language.GetTextValue(prefix + "Annoyed_1")
                : Language.GetTextValue(prefix + "Annoyed_2");
        }

        WeightedRandom<string> chat = new();
        Player player = Main.LocalPlayer;

        // M2: Low player HP (< 40%)
        if (player.statLifeMax2 > 0 && player.statLife < player.statLifeMax2 * 0.4f)
        {
            chat.Add(Language.GetTextValue(prefix + "LowHealth_1"), 3.5);
            chat.Add(Language.GetTextValue(prefix + "LowHealth_2"), 3.5);
        }

        // M3: Weather and special events
        if (Main.bloodMoon && !Main.dayTime)
        {
            chat.Add(Language.GetTextValue(prefix + "BloodMoon_1"), 3.0);
            chat.Add(Language.GetTextValue(prefix + "BloodMoon_2"), 3.0);
            chat.Add(Language.GetTextValue(prefix + "BloodMoon_3"), 3.0);
        }

        if (BirthdayParty.PartyIsUp)
        {
            chat.Add(Language.GetTextValue(prefix + "Party_1"), 2.8);
            chat.Add(Language.GetTextValue(prefix + "Party_2"), 2.8);
        }

        if (player.ZoneGraveyard)
        {
            chat.Add(Language.GetTextValue(prefix + "Graveyard_1"), 2.8);
            chat.Add(Language.GetTextValue(prefix + "Graveyard_2"), 2.8);
        }

        if (Main.IsItStorming)
        {
            chat.Add(Language.GetTextValue(prefix + "Storm_1"), 2.6);
        }
        else if (Main.raining)
        {
            chat.Add(Language.GetTextValue(prefix + "Rain_1"), 2.2);
            chat.Add(Language.GetTextValue(prefix + "Rain_2"), 2.2);
        }

        if (Main.IsItAHappyWindyDay)
        {
            chat.Add(Language.GetTextValue(prefix + "Windy_1"), 2.2);
            chat.Add(Language.GetTextValue(prefix + "Windy_2"), 2.2);
        }

        // M5: Multiplayer presence
        int activePlayerCount = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!p.dead)
            {
                activePlayerCount++;
            }
        }
        if (activePlayerCount >= 2)
        {
            chat.Add(Language.GetTextValue(prefix + "Multiplayer_1"), 1.4);
            chat.Add(Language.GetTextValue(prefix + "Multiplayer_2"), 1.4);
            chat.Add(Language.GetTextValue(prefix + "Multiplayer_3"), 1.4);
        }

        // M5: Signature mod weapons in player inventory
        if (player.HasItem(ModContent.ItemType<RefrainBlade>()))
        {
            chat.Add(Language.GetTextValue(prefix + "Equip_RefrainBlade_1"), 1.6);
            chat.Add(Language.GetTextValue(prefix + "Equip_RefrainBlade_2"), 1.6);
        }

        if (player.HasItem(ModContent.ItemType<FrostFork>()))
        {
            chat.Add(Language.GetTextValue(prefix + "Equip_FrostFork_1"), 1.6);
            chat.Add(Language.GetTextValue(prefix + "Equip_FrostFork_2"), 1.6);
        }

        // M5: Neighbor Town NPC interactions
        AddNeighborDialogue(chat, NPCID.Guide, prefix + "NPC_Guide_1", prefix + "NPC_Guide_2");
        AddNeighborDialogue(chat, NPCID.PartyGirl, prefix + "NPC_PartyGirl_1", prefix + "NPC_PartyGirl_2");
        AddNeighborDialogue(chat, NPCID.TaxCollector, prefix + "NPC_TaxCollector_1", prefix + "NPC_TaxCollector_2");
        AddNeighborDialogue(chat, NPCID.Nurse, prefix + "NPC_Nurse_1", prefix + "NPC_Nurse_2");
        AddNeighborDialogue(chat, NPCID.Clothier, prefix + "NPC_Clothier_1");
        AddNeighborDialogue(chat, NPCID.Princess, prefix + "NPC_Princess_1");

        // M6: Boss progression lines (pre-Moon Lord only; M7 PostML keys are reserved for future story trigger)
        if (NPC.LunarApocalypseIsUp)
        {
            chat.Add(Language.GetTextValue(prefix + "PreMoonLord_1"), 3.0);
            chat.Add(Language.GetTextValue(prefix + "PreMoonLord_2"), 3.0);
        }

        if (NPC.downedPlantBoss && NPC.downedGolemBoss)
        {
            chat.Add(Language.GetTextValue(prefix + "PostPlantGolem_1"), 1.3);
        }

        if (NPC.downedPlantBoss || NPC.downedGolemBoss)
        {
            chat.Add(Language.GetTextValue(prefix + "PostPlantGolem_2"), 1.3);
        }

        if (NPC.downedEmpressOfLight)
        {
            chat.Add(Language.GetTextValue(prefix + "PostEmpressOfLight_1"), 1.4);
        }

        if (NPC.downedQueenSlime)
        {
            chat.Add(Language.GetTextValue(prefix + "PostQueenSlime_1"), 1.2);
        }

        if (NPC.downedMechBossAny)
        {
            chat.Add(Language.GetTextValue(prefix + "PostMechBoss_1"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "PostMechBoss_2"), 1.2);
        }

        if (Main.hardMode)
        {
            chat.Add(Language.GetTextValue(prefix + "PostWallOfFlesh_1"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "PostWallOfFlesh_2"), 1.2);
        }

        if (NPC.downedBoss3)
        {
            chat.Add(Language.GetTextValue(prefix + "PostSkeletron_1"), 1.1);
            chat.Add(Language.GetTextValue(prefix + "PostSkeletron_2"), 1.1);
        }

        if (NPC.downedQueenBee)
        {
            chat.Add(Language.GetTextValue(prefix + "PostQueenBee_1"), 1.1);
        }

        if (NPC.downedBoss2)
        {
            chat.Add(Language.GetTextValue(prefix + "PostEvilBoss_1"), 1.0);
            chat.Add(Language.GetTextValue(prefix + "PostEvilBoss_2"), 1.0);
        }

        if (NPC.downedSlimeKing || NPC.downedBoss1)
        {
            chat.Add(Language.GetTextValue(prefix + "PostEarlyBoss_1"), 1.0);
            chat.Add(Language.GetTextValue(prefix + "PostEarlyBoss_2"), 1.0);
        }

        // M2: Standard day/night baseline pool
        if (Main.dayTime)
        {
            chat.Add(Language.GetTextValue(prefix + "Day_1"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "Day_2"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "Day_3"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "Day_4"), 1.2);
        }
        else
        {
            chat.Add(Language.GetTextValue(prefix + "Night_1"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "Night_2"), 1.2);
            chat.Add(Language.GetTextValue(prefix + "Night_3"), 1.2);
        }

        return chat;
    }

    private static void AddNeighborDialogue(WeightedRandom<string> chat, int npcType, params string[] keys)
    {
        int npcIndex = NPC.FindFirstNPC(npcType);
        if (npcIndex < 0)
        {
            return;
        }

        string givenName = Main.npc[npcIndex].GivenName;
        foreach (string key in keys)
        {
            chat.Add(Language.GetTextValue(key, givenName), 1.3);
        }
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("LegacyInterface.28");
        button2 = Language.GetTextValue("Mods.FracturedRefrain.NPCs.Fer.MysteryBox.Button");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        if (firstButton)
        {
            shop = ShopName;
            return;
        }

        TriggerSecondaryChatButton();
    }

    public void TriggerSecondaryChatButton()
    {
        SoundEngine.PlaySound(SoundID.MenuTick);
        if (NPC.IsShimmerVariant)
        {
            Main.npcChatText = Language.GetTextValue("Mods.FracturedRefrain.NPCs.Fer.Dialogue.Shimmer_2");
            return;
        }

        const string prefix = "Mods.FracturedRefrain.NPCs.Fer.MysteryBox.";
        string notice = Language.GetTextValue(prefix + "Closed");
        if (RehearsalSystem.Available(NPC))
        {
            notice += "\n" + Language.GetTextValue(prefix + "RehearseNow");
        }
        else if (ShatteredFirmamentSystem.InMainWorld && NPC.active && !IsRetreating &&
                 !NPC.downedBoss1 && !NPC.downedMoonlord)
        {
            notice += "\n" + Language.GetTextValue(prefix + "RehearseAfterEye");
        }

        Main.npcChatText = notice + "\n" + Language.GetTextValue(prefix + "OpenPrompt");
    }

    public override void AddShops()
    {
        new NPCShop(Type, ShopName)
            .Add(ItemID.Glowstick)
            .Add(ItemID.BeachBall)
            .Add(ItemID.ConfettiGun)
            .Add(ItemID.RecallPotion)
            .Add(ItemID.WormholePotion)
            .Add(ItemID.SwiftnessPotion, Condition.DownedEyeOfCthulhu)
            .Add(ItemID.ShinePotion, Condition.DownedEyeOfCthulhu)
            .Register();
    }

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = 150;
        knockback = 6f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 24;
        randExtraCooldown = 12;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = ModContent.ProjectileType<FerSparkleTrick>();
        attackDelay = 12;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 11f;
        gravityCorrection = 1.2f;
        randomOffset = 1.2f;
    }
}
