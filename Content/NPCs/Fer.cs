using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using System;
using System.Collections.Generic;
using System.Linq;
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
public sealed class Fer : ModNPC
{
    public const string ShopName = "Shop";

    private static int shimmerHeadIndex;
    private static Profiles.StackedNPCProfile npcProfile;
    private static Asset<Texture2D> barnabyTexture;

    // Local client dialogue pacing fields (per-NPC instance, never static)
    private bool hasGreetedLocally;
    private int rapidChatCount;
    private uint lastChatTick;

    // Client-side Barnaby smooth follow state (per-NPC instance, never static)
    private float barnabyOffsetX;
    private bool barnabyOffsetInitialized;

    public override LocalizedText DeathMessage => this.GetLocalization("DeathMessage");

    public override void Load()
    {
        shimmerHeadIndex = Mod.AddNPCHeadTexture(Type, Texture + "_Shimmer_Head");
        if (!Main.dedServ)
        {
            barnabyTexture = ModContent.Request<Texture2D>(Texture + "_Barnaby");
        }
    }

    public override void Unload()
    {
        npcProfile = null;
        barnabyTexture = null;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 25;

        NPCID.Sets.ExtraFramesCount[Type] = 9;
        NPCID.Sets.AttackFrameCount[Type] = 4;
        NPCID.Sets.DangerDetectRange[Type] = 650;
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
        NPC.defense = 15;
        NPC.lifeMax = 250;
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

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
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

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || NPC.IsShimmerVariant)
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

        Main.npcChatText = Language.GetTextValue("Mods.FracturedRefrain.NPCs.Fer.MysteryBox.OpenPrompt");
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
        damage = 18;
        knockback = 4f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 32;
        randExtraCooldown = 24;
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
