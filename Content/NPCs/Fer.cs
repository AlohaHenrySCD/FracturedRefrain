using System;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.NPCs.Town;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs;

[AutoloadHead]
public sealed partial class Fer : ModNPC
{
    public const string ShopName = "Shop";

    private const float BaseDomainRadius = 600f;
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
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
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
        NPCID.Sets.DangerDetectRange[Type] = (int)BaseDomainRadius;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 70;
        NPCID.Sets.AttackAverageChance[Type] = 0; // Start the throw only against a validated wave target.
        NPCID.Sets.FaceEmote[Type] = ModContent.EmoteBubbleType<FerEmote>();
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
            .SetNPCAffection<AzureLoongTownNPC>(AffectionLevel.Like)
            .SetNPCAffection<LibraryArchivistNPC>(AffectionLevel.Like)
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
        writer.Write((byte)(retreatState | (Defending ? 0x80 : 0)));
        writer.Write((short)Math.Clamp(encoreTimer, 0, EncoreDuration));
        writer.Write(transferSeq);
        writer.WriteVector2(transferBeamTarget);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte state = reader.ReadByte();
        Defending = (state & 0x80) != 0;
        retreatState = (byte)(state & 0x7F);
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
        // Old saves have a second given name. Let TypeName supply the whole localized name.
        if (NPC.HasGivenName)
            NPC.GivenName = string.Empty;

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
            if (Main.netMode != NetmodeID.MultiplayerClient)
                EndDefense();

            if (Main.netMode != NetmodeID.Server)
            {
                UpdateClientVisualState(hasActiveDomainActivity: false);
            }

            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            RunAuthorityDomainLoop();
            if (!Defending)
                TryStepBackFromJug();
        }

        if (Main.netMode != NetmodeID.Server)
            UpdateClientVisualState(encoreTimer > 0);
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

    public override bool CanGoToStatue(bool toKingStatue) => !toKingStatue;
}
