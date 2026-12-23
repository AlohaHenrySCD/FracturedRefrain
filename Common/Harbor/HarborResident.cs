using FracturedRefrain.Content.Items.Harbor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

// 房号和 NPC 类型一一对应。姓名、工作和外观由类型决定，不另存或同步随机名字。
internal abstract class HarborResident(byte id, short appearance) : ModNPC
{
    private static readonly int[] Types = new int[HarborMap.Count];
    internal byte Id { get; } = id;
    internal static int TypeOf(int room) => Types[room];
    internal static string NameOf(int room) => Lang.GetNPCNameValue(Types[room]);
    public override string LocalizationCategory => "HarborResidents";
    public override string Texture => $"Terraria/Images/TownNPCs/{NPCID.Search.GetName(appearance)}_Default";

    public override void SetStaticDefaults()
    {
        Types[Id] = Type;
        Main.npcFrameCount[Type] = Main.npcFrameCount[appearance];
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new() { Hide = true });
    }

    public override void SetDefaults()
    {
        // 港口自己安排住房。原版 townNPC 会另找空房、进住房菜单并写入世界存档。
        NPC.friendly = NPC.dontTakeDamage = true;
        NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.width = 18;
        NPC.height = appearance == NPCID.Angler ? 32 : 40;
        NPC.lifeMax = 250;
        NPC.knockBackResist = 0;
        AnimationType = appearance;
        DrawOffsetY = appearance is NPCID.Clothier or NPCID.Steampunker or NPCID.Angler ? 2 : 0;
    }

    public override bool CheckActive() => false;

    internal static Vector2 Feet(int room) => HarborSystem.Broken(room)
        ? HarborCity.Door(room).ToWorldCoordinates(5 * 16 + 8, 0)
        : HarborCity.Resident(room).ToWorldCoordinates(8, 0);

    internal static bool OnDuty(int room)
    {
        if (!HarborMap.Active || (uint)room >= Types.Length || HarborSystem.Broken(room))
            return false;
        int slot = NPC.FindFirstNPC(Types[room]);
        return slot >= 0 && Main.npc[slot].Bottom == Feet(room);
    }

    public override void AI()
    {
        if (!HarborMap.Active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                HarborResidentSystem.Remove(NPC);
            return;
        }

        NPC.velocity = Vector2.Zero;
        Vector2 feet = Feet(Id);
        if (NPC.Bottom != feet)
        {
            NPC.Bottom = feet;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }
        if (Main.netMode != NetmodeID.Server)
            NPC.netOffset = Vector2.Zero;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode != NetmodeID.Server)
            NPC.spriteDirection = Main.LocalPlayer.Center.X > NPC.Center.X ? 1 : -1;
    }

    private bool SameSpace(Player player) => HarborMap.Active &&
        player.GetModPlayer<HarborPlayer>().Room == (HarborSystem.Broken(Id) ? -1 : Id);

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => SameSpace(Main.LocalPlayer);
    public override Color? GetAlpha(Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || HarborSystem.LegacyRooms || HarborSystem.Broken(Id))
            return null;
        float light = ModContent.GetInstance<HarborView>().InteriorLight(Id);
        return light >= 1 ? null : drawColor * light;
    }

    public override bool PreHoverInteract(bool mouseIntersects) => SameSpace(Main.LocalPlayer);
    public override bool CanChat() => SameSpace(Main.LocalPlayer) && !Main.LocalPlayer.dead && !Main.LocalPlayer.ghost;

    internal bool CanServe(Player player) => NPC.active && player.active && !player.dead && !player.ghost &&
        SameSpace(player) && !HarborSystem.Broken(Id) && NPC.Bottom == Feet(Id) &&
        HarborSystem.Near(player, HarborCity.Resident(Id), 10);

    public override string GetChat() => this.GetLocalizedValue(HarborSystem.Broken(Id) ? "Closed" :
        Id == 8 && HarborSystem.Built ? "Returning" : "Greeting");

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = button2 = "";
        if (!CanServe(Main.LocalPlayer))
            return;
        button = this is HarborVendor ? Language.GetTextValue("LegacyInterface.28") :
            this.GetLocalizedValue("Work");
        button2 = this.GetLocalizedValue(Id == Shipyard.Room ? "Yard" : "Ask");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (!CanServe(Main.LocalPlayer))
            return;
        if (!firstButton && Id == Shipyard.Room && Main.netMode != NetmodeID.Server)
            HarborInterface.OpenYard();
        else if (!firstButton)
            Main.npcChatText = this.GetLocalizedValue("Reply");
        else if (this is HarborVendor)
            shopName = "Shop";
        else
            HarborSystem.Work(Id);
    }
}

internal abstract class HarborVendor(byte id, short appearance, params int[] goods) : HarborResident(id, appearance)
{
    [CloneByReference] private readonly int[] stock = goods;

    protected virtual int[] Stock() => stock;

    // Resolve mod IDs after registration, when shops are built.
    internal int[] Furnishings() => Id switch
    {
        1 => [ModContent.ItemType<HarborTeaTable>(), ModContent.ItemType<HarborChair>()],
        2 => [ModContent.ItemType<HarborReadingLamp>(), ModContent.ItemType<HarborBench>()],
        3 => [ModContent.ItemType<HarborLamppost>(), ModContent.ItemType<HarborStarLantern>()],
        4 => [ModContent.ItemType<HarborRosePot>(), ModContent.ItemType<HarborFlowerBox>(),
            ModContent.ItemType<HarborTrailingVine>()],
        Shipyard.Room => [ModContent.ItemType<HarborBollard>(), ModContent.ItemType<HarborFreight>()],
        _ => []
    };

    public override void AddShops()
    {
        NPCShop shop = new(Type);
        NPCShopDatabase.NoPylons.Add(shop.FullName);
        foreach (int type in Stock())
        {
            Item item = new(type);
            if (item.value <= 0)
                item.shopCustomPrice = Item.buyPrice(silver: 5);
            shop.Add(item);
        }
        foreach (int type in Furnishings())
            shop.Add(type);
        shop.Register();
    }
}

internal sealed class HarborHorne() : HarborVendor(0, NPCID.Clothier,
    ItemID.Seashell, ItemID.Coral, ItemID.Rope, ItemID.FishingPotion);
internal sealed class HarborMia() : HarborVendor(1, NPCID.PartyGirl,
    ItemID.SliceOfCake, ItemID.ApplePie, ItemID.IceCream, ItemID.FruitJuice);
internal sealed class HarborAda() : HarborVendor(2, NPCID.Nurse,
    ItemID.BowlofSoup, ItemID.CookedShrimp, ItemID.Bed, ItemID.ChainLantern);
internal sealed class HarborRoy() : HarborVendor(3, NPCID.Guide,
    ItemID.CopperWatch, ItemID.SilverWatch, ItemID.GoldWatch, ItemID.GrandfatherClock);
internal sealed class HarborNoya() : HarborVendor(4, NPCID.Dryad,
    ItemID.ClayPot, ItemID.DaybloomSeeds, ItemID.MoonglowSeeds, ItemID.WaterleafSeeds, ItemID.FlowerPacketWild);
internal sealed class HarborPatch() : HarborVendor(5, NPCID.Angler,
    ItemID.PaperAirplaneA, ItemID.BouncyGlowstick, ItemID.BeachBall, ItemID.BubbleWand);
internal sealed class HarborIsaac() : HarborVendor(6, NPCID.Wizard,
    ItemID.StarinaBottle, ItemID.Glass, ItemID.NightOwlPotion, ItemID.FeatherfallPotion);
internal sealed class HarborVera() : HarborVendor(7, NPCID.Steampunker,
    ItemID.Book, ItemID.Bookcase, ItemID.Candle, ItemID.PaperAirplaneB);
internal sealed class HarborBruno() : HarborVendor(Shipyard.Room, NPCID.Demolitionist)
{
    protected override int[] Stock() => System.Array.ConvertAll(Shipyard.Materials, material => material.Type);
}
internal sealed class HarborCecil() : HarborResident(9, NPCID.Painter);
internal sealed class HarborLia() : HarborResident(10, NPCID.Stylist);
internal sealed class HarborMori() : HarborResident(11, NPCID.Mechanic);
internal sealed class HarborOde() : HarborResident(12, NPCID.TaxCollector);
internal sealed class HarborFinn() : HarborResident(13, NPCID.Pirate);
