using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

// 旅客不登记为房主，保留艾达的姓名、商店和住宅编号。
internal sealed class HarborStranger : ModNPC
{
    internal const int Inn = 2;
    internal static bool Open => HarborMap.Active && HarborSystem.HasArcade && !HarborSystem.Broken(Inn);
    private static Point Spot => HarborCity.Entry(Inn) + new Point(3, 0); // 一楼酒桶旁
    internal static Vector2 Feet => Spot.ToWorldCoordinates(8, 0);
    private bool requested;

    public override string LocalizationCategory => "HarborResidents";
    public override string Texture => "Terraria/Images/TownNPCs/SkeletonMerchant_Default";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.SkeletonMerchant];
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new() { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.friendly = NPC.dontTakeDamage = true;
        NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.width = 18;
        NPC.height = 40;
        NPC.lifeMax = 250;
        NPC.knockBackResist = 0;
        AnimationType = NPCID.SkeletonMerchant;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        if (!Open)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                HarborResidentSystem.Remove(NPC);
            return;
        }

        NPC.velocity = Vector2.Zero;
        NPC.Bottom = Feet;
        if (Main.netMode != NetmodeID.Server)
            NPC.netOffset = Vector2.Zero;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        // 隔一阵回头张望，攀谈时才老实朝向来人。
        int facing = Main.LocalPlayer.Center.X > NPC.Center.X ? 1 : -1;
        uint tick = Main.GameUpdateCount % 240;
        bool glance = Main.LocalPlayer.TalkNPC != NPC && tick is >= 190 and < 222;
        NPC.spriteDirection = glance ? -facing : facing;
        NPC.rotation = glance ? -.09f * facing : 0f;
    }

    private static bool Inside(Player player) => Open && player.GetModPlayer<HarborPlayer>().Room == Inn;
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => Inside(Main.LocalPlayer);
    public override bool PreHoverInteract(bool mouseIntersects) => Inside(Main.LocalPlayer);

    public override Color? GetAlpha(Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || HarborSystem.LegacyRooms)
            return null;
        return drawColor * ModContent.GetInstance<HarborView>().InteriorLight(Inn);
    }

    private static bool InReach(Player player) => player.active && !player.dead && !player.ghost &&
        Inside(player) && HarborSystem.Near(player, Spot, 8);

    internal static bool CanTrade(Player player)
    {
        if (!InReach(player))
            return false;
        int slot = NPC.FindFirstNPC(ModContent.NPCType<HarborStranger>());
        return slot >= 0 && Main.npc[slot].Bottom == Feet;
    }

    public override bool CanChat() => NPC.active && InReach(Main.LocalPlayer) && NPC.Bottom == Feet;

    public override string GetChat()
    {
        requested = false;
        return this.GetLocalizedValue("Greeting");
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = button2 = "";
        if (requested || !CanChat())
            return;
        bool leaf = Main.LocalPlayer.HasItem(HarborArcade.LeafType);
        button = this.GetLocalizedValue(leaf ? "TradeLeaf" : "Ask");
        if (Main.LocalPlayer.HasItem(HarborArcade.FlameType))
            button2 = this.GetLocalizedValue("TradeFlame");
        else if (leaf)
            button2 = this.GetLocalizedValue("Ask");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (requested || !CanChat())
            return;
        Main.npcChatText = this.GetLocalizedValue("Hint");
        if (!Main.LocalPlayer.HasItem(firstButton ? HarborArcade.LeafType : HarborArcade.FlameType))
            return;
        // 本次对话只提交一次。等下次搭话再展示换回选项。
        requested = true;
        HarborSystem.Request(firstButton ? HarborAction.TradeLeaf : HarborAction.TradeFlame, Inn);
    }
}

internal sealed class HarborStrangerSystem : ModSystem
{
    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !HarborStranger.Open)
            return;

        bool present = false;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not HarborStranger)
                continue;
            if (present)
                HarborResidentSystem.Remove(npc);
            present = true;
        }
        if (present)
            return;

        Vector2 feet = HarborStranger.Feet;
        int slot = NPC.NewNPC(Entity.GetSource_TownSpawn(), (int)feet.X, (int)feet.Y, ModContent.NPCType<HarborStranger>());
        if (slot < Main.maxNPCs)
            Main.npc[slot].netUpdate = true;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.LocalPlayer.TalkNPC?.ModNPC is not HarborStranger guest ||
            guest.CanChat())
            return;
        Main.npcChatText = "";
        Main.LocalPlayer.SetTalkNPC(-1);
    }
}
