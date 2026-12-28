using System.Collections.Generic;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Items.Placeable;
using FracturedRefrain.Content.Projectiles.Library;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Events;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town;

[AutoloadHead]
public sealed class LibraryArchivistNPC : ModNPC
{
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 25;
        NPCID.Sets.HatOffsetY[Type] = 2;
        NPCID.Sets.ExtraFramesCount[Type] = 9;
        NPCID.Sets.AttackFrameCount[Type] = 4;
        NPCID.Sets.DangerDetectRange[Type] = 550;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 50;
        NPCID.Sets.AttackAverageChance[Type] = 25;
        NPC.Happiness
            .SetNPCAffection(NPCID.Guide, AffectionLevel.Like)
            .SetNPCAffection<Fer>(AffectionLevel.Like)
            .SetBiomeAffection<ForestBiome>(AffectionLevel.Like)
            .SetBiomeAffection<UndergroundBiome>(AffectionLevel.Dislike)
            .SetBiomeAffection<CorruptionBiome>(AffectionLevel.Hate)
            .SetBiomeAffection<CrimsonBiome>(AffectionLevel.Hate);
    }

    public override List<string> SetNPCNameList() =>
        new() { this.GetLocalization("Name1").Value, this.GetLocalization("Name2").Value, this.GetLocalization("Name3").Value };

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement(this.GetLocalizationKey("Bestiary")));
    }

    public override void SetDefaults()
    {
        NPC.townNPC = NPC.friendly = true;
        NPC.width = 18;
        NPC.height = 40;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 15;
        NPC.defense = 15;
        NPC.lifeMax = 250;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;
        DrawOffsetY = -4;
        AnimationType = NPCID.Guide;
    }

    public override bool CanGoToStatue(bool toKingStatue) => toKingStatue;

    public override bool CanTownNPCSpawn(int numTownNPCs) =>
        ShatteredFirmamentSystem.InMainWorld && (GrandLibraryWorldSystem.HasLibrary || Main.hardMode);

    public override string GetChat()
    {
        if (Main.bloodMoon && Main.rand.NextBool())
            return this.GetLocalization("BloodMoon").Value;
        if (BirthdayParty.PartyIsUp && Main.rand.NextBool())
            return this.GetLocalization("Party").Value;

        if (Main.rand.NextBool(4))
        {
            List<string> neighbors = new();
            foreach (NPC other in Main.ActiveNPCs)
            {
                if (!NPC.WithinRange(other.Center, 1600))
                    continue;
                if (other.type == NPCID.Guide)
                    neighbors.Add("GuideNeighbor");
                if (other.ModNPC is Fer { IsRetreating: false } && !other.IsShimmerVariant)
                    neighbors.Add("FerNeighbor");
            }
            if (neighbors.Count > 0)
                return this.GetLocalization(Main.rand.Next(neighbors)).Value;
        }

        if (Main.rand.NextBool(4))
            return this.GetLocalization(Main.dayTime ? "Day" : "Night").Value;
        if (GrandLibraryWorldSystem.DownedBlankNotebook)
            return this.GetLocalization(Main.rand.NextBool() ? "Filed" : "LastPage").Value;
        if (!GrandLibraryWorldSystem.HasLibrary)
            return this.GetLocalization(NPC.downedGolemBoss ? "Bookcase" : "NoLibrary").Value;

        int stage = NPC.downedGolemBoss ? 4 : Main.hardMode ? 2 : 0;
        int line = Main.rand.Next(5) == 0 ? 6 : stage + Main.rand.Next(2);
        return Language.GetTextValue(GrandLibraryWorldSystem.TextKey + "Chat" + line);
    }

    public override void SetChatButtons(ref string button, ref string button2) =>
        button = Language.GetTextValue("LegacyInterface.28");

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        if (firstButton)
            shop = "Shop";
    }

    public override void AddShops() => new NPCShop(Type)
        .Add<Common.Hardmode.Outings.ParkAlbum>(Condition.Hardmode)
        .Add<Common.Hardmode.Outings.MirrorHandle>(Condition.Hardmode)
        .Add(ItemID.Book)
        .Add(ItemID.Bookcase)
        .Add(ItemID.Candle)
        .Add(ItemID.ChainLantern)
        .Add<ChewedPage>(Condition.Hardmode)
        // Keep the shortcut above the bookmark resale price even with shop discounts.
        .Add(new Item(ModContent.ItemType<OrigamiCardstock>()) { shopCustomPrice = Item.buyPrice(gold: 1) },
            Condition.Hardmode)
        .Add<SketchPaperBlock>(Condition.Hardmode)
        .Add<SketchWorkbench>(Condition.Hardmode)
        .Add<EraserBlock>(Condition.Hardmode)
        .Add<NotebookBindingBlock>(Condition.Hardmode)
        .Add<RulerPlatform>(Condition.Hardmode)
        .Add<SketchLamp>(Condition.Hardmode)
        .Add<PaperclipChain>(Condition.Hardmode)
        .Add(ItemID.PaperAirplaneA)
        .Add(ItemID.Rope)
        .Add(ItemID.SpelunkerGlowstick)
        .Add(ItemID.SpellTome, Condition.DownedGolem)
        .Add(ItemID.SpelunkerPotion, Condition.DownedGolem)
        .Register();

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = 22;
        knockback = 3f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 26;
        randExtraCooldown = 10;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = ModContent.ProjectileType<LibraryPageProj>();
        attackDelay = 1;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 10f;
        gravityCorrection = 0.2f;
        randomOffset = 0.3f;
    }
}
