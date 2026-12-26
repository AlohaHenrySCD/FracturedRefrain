using System.Collections.Generic;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.StarSeaPort;

public abstract class PortResident : ModNPC
{
    public override string LocalizationCategory => "StarSeaPort.NPCs";
    internal static string Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.FracturedRefrain.StarSeaPort." + key, args);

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
    }

    public override void SetDefaults()
    {
        NPC.townNPC = NPC.friendly = true;
        NPC.width = 18;
        NPC.height = 40;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = NPC.defense = 15;
        NPC.lifeMax = 250;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;
        DrawOffsetY = -4;
        AnimationType = NPCID.Guide;
    }

    public sealed override bool CanTownNPCSpawn(int numTownNPCs) => PortResidentRegistry.CanSpawn(Type);
    public override List<string> SetNPCNameList() => [Text($"NPCs.{Name}.Given")];

    public override string GetChat() =>
        Text($"NPCs.{Name}.Chat" + (PortTown.Upset && Main.rand.NextBool() ? "Upset" : Main.rand.Next(5).ToString()));

    public override void SetChatButtons(ref string button, ref string button2) =>
        button = Language.GetTextValue("LegacyInterface.28");

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        if (firstButton)
            shop = "Shop";
    }

    // Placeable items default to zero value. Set a shop price without
    // changing the resale value or other uses of the building kit.
    protected static Item Stock(PortItem item)
    {
        var stock = new Item(item.Type);
        int copper = item switch
        {
            PortPortalDoor or PortStarBeaconTileItem or PortTelescopeItem => 5000,
            PortBronzeGiltBlockItem => 100,
            _ when stock.createWall > 0 => 5,
            _ when stock.createTile >= TileID.Dirt && Main.tileSolid[stock.createTile] && !Main.tileFrameImportant[stock.createTile] => 20,
            PortStairPlatformItem or PortHoistChainItem => 10,
            _ => 500
        };
        stock.shopCustomPrice = copper;
        return stock;
    }

    protected static Item Stock<T>() where T : PortItem => Stock(ModContent.GetInstance<T>());

    public override void TownNPCAttackStrength(ref int damage, ref float knockback) => (damage, knockback) = (22, 3);
    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown) =>
        (cooldown, randExtraCooldown) = (26, 10);
    public override void TownNPCAttackProj(ref int projType, ref int attackDelay) =>
        (projType, attackDelay) = (ProjectileID.ThrowingKnife, 1);
    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset) =>
        (multiplier, gravityCorrection, randomOffset) = (10, .2f, .3f);
}
