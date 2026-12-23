using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Accessories;
using FracturedRefrain.Content.Items.Consumables;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town;

[AutoloadHead]
public sealed class AzureLoongTownNPC : ModNPC
{
    private bool appeared, suggestedMirror;
    private static bool Away => NPC.AnyNPCs(ModContent.NPCType<AzureLoong>());

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 25;
        NPCID.Sets.HatOffsetY[Type] = -38;
        NPCID.Sets.ExtraFramesCount[Type] = 9;
        NPCID.Sets.AttackFrameCount[Type] = 4;
        NPCID.Sets.DangerDetectRange[Type] = 700;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 60;
        NPCID.Sets.AttackAverageChance[Type] = 30;
        NPC.Happiness
            .SetBiomeAffection<ForestBiome>(AffectionLevel.Like)
            .SetBiomeAffection<SnowBiome>(AffectionLevel.Like)
            .SetBiomeAffection<UndergroundBiome>(AffectionLevel.Dislike)
            .SetBiomeAffection<DesertBiome>(AffectionLevel.Dislike);
    }

    public override void SetDefaults()
    {
        NPC.townNPC = NPC.friendly = true;
        NPC.width = 18;
        NPC.height = 40;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 18;
        NPC.defense = 15;
        NPC.lifeMax = 250;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;
        // The soles reach the last row. Cancel Terraria's four-pixel drawing offset.
        DrawOffsetY = -4;
        AnimationType = NPCID.Guide;
    }

    public override void PartyHatPosition(ref Vector2 position, ref SpriteEffects spriteEffects)
    {
        // Terraria lifts both the seated sprite and its hat. The painted crown drops another 8 px.
        if (NPC.ai[0] == 5f)
            position.Y += 8;
    }

    public override bool CanGoToStatue(bool toKingStatue) => toKingStatue;

    public override bool CanTownNPCSpawn(int numTownNPCs) =>
        AzureLoongWorldSystem.Fate == AzureLoongFate.Spared && !Away;

    public override bool PreAI()
    {
        bool away = Away;
        NPC.hide = NPC.dontTakeDamage = NPC.noGravity = away;
        if (away)
        {
            NPC.velocity = Vector2.Zero;
            if (Main.netMode != NetmodeID.Server && Main.LocalPlayer.talkNPC == NPC.whoAmI)
            {
                Main.LocalPlayer.SetTalkNPC(-1);
                Main.npcChatText = "";
            }
        }
        if (Main.netMode != NetmodeID.Server && !away && !appeared)
        {
            for (int i = 0; i < 16; i++)
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(18f, 28f);
                Dust.NewDustPerfect(NPC.Center + offset, DustID.Electric, offset * 0.07f, Scale: 1.25f).noGravity = true;
            }
        }
        appeared = !away;
        return !away;
    }

    public override bool CanChat() => !Away;

    public override string GetChat()
    {
        const string story = "Mods.FracturedRefrain.LoongStory.";
        if (!suggestedMirror)
        {
            suggestedMirror = true;
            return Language.GetTextValue(story + "Mirror");
        }

        bool neighbor = false;
        if (!NPC.downedMoonlord)
        {
            foreach (NPC other in Main.ActiveNPCs)
            {
                if (other.ModNPC is Fer { IsRetreating: false } && !other.IsShimmerVariant &&
                    NPC.WithinRange(other.Center, 1600))
                {
                    neighbor = true;
                    break;
                }
            }
        }
        // The old third line offers a spar, which closes in Hardmode.
        int oldLines = Main.hardMode ? 2 : 3;
        int roll = Main.rand.Next(oldLines + (neighbor ? 5 : 3));
        if (roll < oldLines)
            return Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Chat" + roll);
        string line = (roll - oldLines) switch
        {
            0 => "Mirror",
            1 => "Lodging",
            2 => "Road",
            3 => "Sky",
            _ => "Bakery",
        };
        return Language.GetTextValue(story + line);
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("LegacyInterface.28");
        button2 = Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Spar");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        if (Away)
            return;
        if (firstButton)
            shop = "Shop";
        else if (Main.hardMode)
            Main.npcChatText = Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.HardmodeSparBlocked");
        else
            // Vanilla still indexes talkNPC after this callback. PreAI closes chat once the spar starts.
            PacketHandler.Request(PacketType.AzureLoongSparRequest);
    }

    public override void AddShops() => new NPCShop(Type)
        .Add<StormcallerBell>()
        .Add<ThunderInfusionPotion>()
        .Add<WindstrideBoots>()
        .Register();

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = 24;
        knockback = 3;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 22;
        randExtraCooldown = 10;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = ModContent.ProjectileType<LoongTownBolt>();
        attackDelay = 1;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 12;
        gravityCorrection = randomOffset = 0;
    }
}
