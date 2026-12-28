using System;
using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.NPCs.Town;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.UI;
using FracturedRefrain.Content.Items.Weapons;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Content.NPCs;

internal enum FerPortraitMood { Smile, Sleepy, Annoyed, Serious, Shimmer, Suitcase, Quilt }

public sealed partial class Fer : ModNPC
{
    private const string Dialogue = "Mods.FracturedRefrain.NPCs.Fer.Dialogue.";
    private string selectedLine = string.Empty;
    private string selectedText;
    private uint? lastAnnoyed;

    internal static FerPortraitMood MoodFor(string key, byte retreat, bool shimmer, bool investigation)
    {
        if (retreat != 0)
            return retreat == 2 ? FerPortraitMood.Quilt : FerPortraitMood.Suitcase;
        if (investigation)
            return FerPortraitMood.Serious;
        if (shimmer)
            return FerPortraitMood.Shimmer;
        if (key.StartsWith("Annoyed_", StringComparison.Ordinal))
            return FerPortraitMood.Annoyed;
        if (key.StartsWith("Night_", StringComparison.Ordinal))
            return FerPortraitMood.Sleepy;
        if (key.StartsWith("BloodMoon_", StringComparison.Ordinal) ||
            key.StartsWith("LowHealth_", StringComparison.Ordinal) || key.StartsWith("PreMoonLord_", StringComparison.Ordinal) ||
            key is "Storm_1" or "ParkAfterHours")
            return FerPortraitMood.Serious;
        return FerPortraitMood.Smile;
    }

    internal FerPortraitMood PortraitMood(string text) =>
        MoodFor(text != null && text == selectedText ? selectedLine : "", retreatState, NPC.IsShimmerVariant,
            text == Language.GetTextValue(Expedition.WatchLine) || text == Language.GetTextValue(Expedition.Prefix + "Fer"));

    private string Speak(string key, string name = null)
    {
        selectedLine = key;
        return selectedText = name == null ? Language.GetTextValue(Dialogue + key) : Language.GetTextValue(Dialogue + key, name);
    }

    public override string GetChat()
    {
        selectedText = null;
        if (Main.netMode == NetmodeID.Server)
            return string.Empty;

        if (IsRetreating)
        {
            pokeShakeTimer = 22;
            SoundStyle pokeSound = retreatState == 2
                ? SoundID.Grass with { Volume = 0.55f, Pitch = 0.25f }
                : SoundID.Dig with { Volume = 0.5f, Pitch = 0.22f };
            SoundEngine.PlaySound(pokeSound, NPC.Center);

            if (retreatState == 2)
            {
                return Main.rand.NextBool()
                    ? Speak("RetreatShimmer_1")
                    : Speak("RetreatShimmer_2");
            }

            return Main.rand.NextBool()
                ? Speak("RetreatNormal_1")
                : Speak("RetreatNormal_2");
        }

        // The park hint remains available in shimmer, with Barnaby silent.
        if (NPC.IsShimmerVariant)
        {
            int line = Main.rand.Next(Main.hardMode ? 6 : 5);
            return Speak(line == 5 ? "ParkAfterHours" : $"Shimmer_{line + 1}");
        }

        if (CanReactToJug && HoldingFullJug(Main.LocalPlayer))
            return JugGreeting();

        uint now = Main.GameUpdateCount;
        rapidChatCount = now - lastChatTick <= 120u ? rapidChatCount + 1 : 1;
        lastChatTick = now;

        // M2: First meeting in this local session
        if (!hasGreetedLocally)
        {
            hasGreetedLocally = true;
            return Main.rand.NextBool()
                ? Speak("FirstMeet_1")
                : Speak("FirstMeet_2");
        }

        if (rapidChatCount >= 4 && (!lastAnnoyed.HasValue || now - lastAnnoyed.Value >= 600u))
        {
            rapidChatCount = 0;
            lastAnnoyed = now;
            return Main.rand.NextBool()
                ? Speak("Annoyed_1")
                : Speak("Annoyed_2");
        }

        WeightedRandom<(string Key, string Name)> chat = new();
        WeightedRandom<string> recent = new();
        Player player = Main.LocalPlayer;
        string latest = player.GetModPlayer<FerStoryPlayer>().RecentPool;
        void Add(string key, double weight)
        {
            chat.Add((key, null), weight);
            if (latest != null && key.StartsWith(latest, StringComparison.Ordinal))
                recent.Add(key);
        }

        // M2: Low player HP (< 40%)
        if (player.statLifeMax2 > 0 && player.statLife < player.statLifeMax2 * 0.4f)
        {
            Add("LowHealth_1", 3.5);
            Add("LowHealth_2", 3.5);
        }

        // M3: Weather and special events
        if (Main.bloodMoon && !Main.dayTime)
        {
            Add("BloodMoon_1", 3.0);
            Add("BloodMoon_2", 3.0);
            Add("BloodMoon_3", 3.0);
        }

        if (BirthdayParty.PartyIsUp)
        {
            Add("Party_1", 2.8);
            Add("Party_2", 2.8);
        }

        if (player.ZoneGraveyard)
        {
            Add("Graveyard_1", 2.8);
            Add("Graveyard_2", 2.8);
        }

        if (Main.IsItStorming)
        {
            Add("Storm_1", 2.6);
        }
        else if (Main.raining)
        {
            Add("Rain_1", 2.2);
            Add("Rain_2", 2.2);
        }

        if (Main.IsItAHappyWindyDay)
        {
            Add("Windy_1", 2.2);
            Add("Windy_2", 2.2);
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
            Add("Multiplayer_1", 1.4);
            Add("Multiplayer_2", 1.4);
            Add("Multiplayer_3", 1.4);
        }

        // M5: Signature mod weapons in player inventory
        if (player.HasItem(ModContent.ItemType<RefrainBlade>()))
        {
            Add("Equip_RefrainBlade_1", 1.6);
            Add("Equip_RefrainBlade_2", 1.6);
        }

        if (player.HasItem(ModContent.ItemType<FrostFork>()))
        {
            Add("Equip_FrostFork_1", 1.6);
            Add("Equip_FrostFork_2", 1.6);
        }

        // M5: Neighbor Town NPC interactions
        AddNeighborDialogue(chat, NPCID.Guide, "NPC_Guide_1", "NPC_Guide_2");
        AddNeighborDialogue(chat, NPCID.PartyGirl, "NPC_PartyGirl_1", "NPC_PartyGirl_2");
        AddNeighborDialogue(chat, NPCID.TaxCollector, "NPC_TaxCollector_1", "NPC_TaxCollector_2");
        AddNeighborDialogue(chat, NPCID.Nurse, "NPC_Nurse_1", "NPC_Nurse_2");
        AddNeighborDialogue(chat, NPCID.Clothier, "NPC_Clothier_1");
        AddNeighborDialogue(chat, NPCID.Princess, "NPC_Princess_1");

        AddNeighborDialogue(chat, ModContent.NPCType<AzureLoongTownNPC>(), "NPC_Loong_1", "NPC_Loong_2");
        AddNeighborDialogue(chat, ModContent.NPCType<LibraryArchivistNPC>(), "NPC_Archivist_1");

        // M6: Only eligible lines can also enter the short-lived first-kill pool.
        if (NPC.LunarApocalypseIsUp)
        {
            Add("PreMoonLord_1", 3.0);
            Add("PreMoonLord_2", 3.0);
        }

        if (NPC.downedPlantBoss && NPC.downedGolemBoss)
        {
            Add("PostPlantGolem_1", 1.3);
        }

        if (NPC.downedPlantBoss || NPC.downedGolemBoss)
        {
            Add("PostPlantGolem_2", 1.3);
        }

        if (NPC.downedEmpressOfLight)
        {
            Add("PostEmpressOfLight_1", 1.4);
        }

        if (NPC.downedQueenSlime)
        {
            Add("PostQueenSlime_1", 1.2);
        }

        if (NPC.downedMechBossAny)
        {
            Add("PostMechBoss_1", 1.2);
            Add("PostMechBoss_2", 1.2);
        }

        if (Main.hardMode)
        {
            Add("ParkAfterHours", 1.2);
            Add("PostWallOfFlesh_1", 1.2);
            Add("PostWallOfFlesh_2", 1.2);
        }

        if (NPC.downedBoss3)
        {
            Add("PostSkeletron_1", 1.1);
            Add("PostSkeletron_2", 1.1);
        }

        if (NPC.downedQueenBee)
        {
            Add("PostQueenBee_1", 1.1);
        }

        if (NPC.downedBoss2)
        {
            Add("PostEvilBoss_1", 1.0);
            Add("PostEvilBoss_2", 1.0);
        }

        if (NPC.downedSlimeKing || NPC.downedBoss1)
        {
            Add("PostEarlyBoss_1", 1.0);
            Add("PostEarlyBoss_2", 1.0);
        }

        // M2: Standard day/night baseline pool
        if (Main.dayTime)
        {
            Add("Day_1", 1.2);
            Add("Day_2", 1.2);
            Add("Day_3", 1.2);
            Add("Day_4", 1.2);
        }
        else
        {
            Add("Night_1", 1.2);
            Add("Night_2", 1.2);
            Add("Night_3", 1.2);
        }

        if (recent.elements.Count > 0 && Main.rand.NextBool(3))
            return Speak(recent.Get());
        var chosen = chat.Get();
        return Speak(chosen.Key, chosen.Name);
    }

    private void AddNeighborDialogue(WeightedRandom<(string Key, string Name)> chat, int npcType, params string[] keys)
    {
        int npcIndex = NPC.FindFirstNPC(npcType);
        if (npcIndex < 0)
        {
            return;
        }

        NPC neighbor = Main.npc[npcIndex];
        if (neighbor.ModNPC != null && (!NPC.WithinRange(neighbor.Center, 1600) || !neighbor.ModNPC.CanChat()))
            return;
        string givenName = neighbor.GivenOrTypeName;
        foreach (string key in keys)
        {
            chat.Add((key, givenName), 1.3);
        }
    }

    internal bool CanShop => !IsRetreating;
    internal bool CanAirdrop => CanShop && !NPC.IsShimmerVariant && ShatteredFirmamentSystem.InMainWorld;

    internal void DeclineService()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = .5f, Pitch = -.2f });
        Main.npcChatText = IsRetreating ? Speak(retreatState == 2 ? "QuiltClosed" : "SuitcaseClosed")
            : NPC.IsShimmerVariant ? Speak("ShimmerClosed") : Language.GetTextValue("Mods.FracturedRefrain.FerAirdrop.Invalid");
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = CanShop ? Language.GetTextValue("LegacyInterface.28") : string.Empty;
        button2 = IsRetreating ? string.Empty : Language.GetTextValue("Mods.FracturedRefrain.NPCs.Fer.MysteryBox.Button");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        if (firstButton)
        {
            if (CanShop)
                shop = ShopName;
            else
            {
                shop = null;
                DeclineService();
            }
            return;
        }

        TriggerSecondaryChatButton();
    }

    public void TriggerSecondaryChatButton()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        if (!CanAirdrop)
        {
            DeclineService();
            return;
        }

        SoundEngine.PlaySound(SoundID.MenuTick);
        ModContent.GetInstance<FerDialoguePortraitSystem>().OpenAirdrop(NPC);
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
}
