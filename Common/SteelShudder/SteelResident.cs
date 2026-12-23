using System;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.Items.SteelShudder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

internal abstract class SteelResident(int id) : ModNPC
{
    internal const int Count = 11;
    internal static readonly int[] Types = new int[Count];
    internal int Id { get; } = id;
    internal int Room => Id < 8 ? 20 + Id : -1;
    internal int Serial => (int)NPC.ai[3];
    private int line;
    internal const int Window = 12;
    private readonly (uint Tick, int Serial, Rectangle Box)[] history = new (uint, int, Rectangle)[Window];

    internal void Remember(uint tick) => history[tick % Window] = (tick, Serial, NPC.Hitbox);

    // Only match a real position of this instance. Do not inflate the target or
    // combine positions into a swept rectangle that includes empty road.
    internal bool Matches(Func<Rectangle, bool> test)
    {
        if (test(NPC.Hitbox)) return true;
        if (Main.netMode == NetmodeID.MultiplayerClient) return false;
        foreach (var sample in history)
            if (sample.Serial == Serial && Main.GameUpdateCount - sample.Tick < Window && test(sample.Box))
                return true;
        return false;
    }

    internal bool Visible(Player player, Rectangle box) =>
        Collision.CanHitLine(player.position, player.width, player.height,
            box.Location.ToVector2(), box.Width, box.Height);

    public override string LocalizationCategory => "SteelShudder";

    public override void SetStaticDefaults()
    {
        Types[Id] = Type;
        Main.npcFrameCount[Type] = 6;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new() { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.friendly = NPC.dontTakeDamage = NPC.dontTakeDamageFromHostiles = NPC.netAlways = true;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.chaseable = false;
        NPC.aiStyle = -1;
        NPC.width = 22;
        NPC.height = 44;
        NPC.lifeMax = 250;
        NPC.knockBackResist = NPC.npcSlots = NPC.value = 0;
    }

    public override bool CheckActive() => false;
    public override bool? CanBeHitByProjectile(Projectile p) => false;
    public override bool? CanBeHitByItem(Player p, Item item) => false;
    public override bool PreKill() => false;

    internal static (int Left, int Right, int Floor) Route(int index)
    {
        if (index < 8)
        {
            Point door = SteelRooms.Entry(20 + index);
            return (door.X - 6, door.X - 3, door.Y);
        }
        return index switch
        {
            8 => (1908, 2044, HarborMap.Ground),
            9 => (1596, 1898, HarborMap.Ground),
            _ => (2054, 2120, HarborMap.Ground)
        };
    }

    public override void AI()
    {
        if (!SteelLawSystem.Active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) HarborResidentSystem.Remove(NPC);
            return;
        }
        var (left, right, floor) = Route(Id);
        float min = left * 16 + 8, max = right * 16 + 8;
        NPC.Bottom = new(Math.Clamp(NPC.Bottom.X, min, max), floor * 16);
        NPC.velocity = NPC.netOffset = Vector2.Zero;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Remember(Main.GameUpdateCount);
            bool talking = false;
            foreach (Player p in Main.ActivePlayers)
                if (p.TalkNPC == NPC && CanTalk(p) && (SteelLawSystem.Alert == 0 || CanServe(p)))
                {
                    talking = true;
                    break;
                }
            if (talking != (NPC.ai[2] != 0))
            {
                NPC.ai[2] = talking ? 1 : 0;
                NPC.netUpdate = true;
            }
        }
        if (NPC.ai[2] != 0) return;
        bool panic = SteelLawSystem.Alert != 0;
        if (NPC.ai[1] > 0 && !panic)
        {
            NPC.ai[1]--;
            return;
        }
        float dx = (NPC.ai[0] > 0 ? max : min) - NPC.Bottom.X;
        float speed = panic ? 3.8f : Id == 9 ? 2.8f : .8f;
        if (dx != 0)
            NPC.velocity.X = Math.Clamp(dx, -speed, speed);
        else
        {
            NPC.ai[0] = NPC.ai[0] > 0 ? -1 : 1;
            NPC.ai[1] = 100 + Id * 13;
            if (Main.netMode != NetmodeID.MultiplayerClient) NPC.netUpdate = true;
        }
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode == NetmodeID.Server) return;
        int tick = (int)++NPC.frameCounter + Id * 11;
        NPC.frame.Y = frameHeight * (NPC.velocity.X == 0 ? tick % 150 < 10 ? 1 : 0 : 2 + tick / 7 % 4);
        NPC.spriteDirection = NPC.velocity.X == 0 ? Main.LocalPlayer.Center.X > NPC.Center.X ? 1 : -1 : Math.Sign(NPC.velocity.X);
    }

    internal bool SameSpace(Player player)
    {
        if (!SteelLawSystem.Active || player.GetModPlayer<HarborPlayer>() is not
            { InHarbor: true, Region: SteelMap.Region, Sailing: false } visit || visit.Room != Room)
            return false;
        Point tile = player.Center.ToTileCoordinates();
        return Room >= 0 ? SteelRooms.Hall(Room).Contains(tile) :
            SteelMap.Land(tile.X) && tile.Y is >= HarborMap.Ceiling and < HarborMap.Floor;
    }

    internal bool CanTalk(Player p) => NPC.active && NPC.life > 0 && p.active && !p.dead && !p.ghost &&
        SameSpace(p) && p.WithinRange(NPC.Center, 9 * 16);
    internal bool CanServe(Player p) => HasShop && CanTalk(p) && !p.GetModPlayer<SteelPlayer>().SteelBanned;
    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor) => SameSpace(Main.LocalPlayer);
    public override Color? GetAlpha(Color drawColor) => Room < 0 || Main.netMode == NetmodeID.Server
        ? null : drawColor * ModContent.GetInstance<HarborView>().InteriorLight(Room);
    public override bool PreHoverInteract(bool mouseIntersects) => SameSpace(Main.LocalPlayer);
    public override bool CanChat() => Main.netMode != NetmodeID.Server && CanTalk(Main.LocalPlayer);

    internal static bool LocalClothes(Player p)
    {
        Item Visible(int i) => p.armor[i + 10].IsAir ? p.armor[i] : p.armor[i + 10];
        return Visible(0).ModItem is StreetCap && Visible(1).ModItem is StreetJacket && Visible(2).ModItem is StreetJeans;
    }

    internal static string Topic(Player p, int alert) => alert > 0 ? "Evacuate" : LocalClothes(p) ? "Local" :
        p.wings > 0 || p.wingTimeMax > 0 && p.controlJump && p.velocity.Y < 0 ? "Flight" :
        p.numMinions > 0 || p.slotsMinions > 0 ? "Robot" :
        p.armor[0].defense + p.armor[1].defense + p.armor[2].defense >= 40 ||
        p.HeldItem.damage >= 60 || p.HeldItem.mana > 0 ? "Cosplay" : "Daily";

    public override string GetChat()
    {
        if (!CanChat()) return "";
        string topic = Topic(Main.LocalPlayer, SteelLawSystem.Alert);
        return topic == "Daily" ? this.GetLocalizedValue("Line" + line++ % 2) :
            Language.GetTextValue("Mods.FracturedRefrain.SteelShudder." + topic + Id % 3);
    }

    protected virtual bool HasShop => Room is 21 or 23 or 24 or 26 or 27;
    protected virtual void Stock(NPCShop shop)
    {
        switch (Room)
        {
            case 21:
                shop.Add<StreetCap>().Add<StreetJacket>().Add<StreetJeans>()
                    .Add<CityStone>().Add<PavingBrick>().Add<WhitePanel>().Add<CurtainGlass>()
                    .Add<CityStoneWall>().Add<PavingBrickWall>().Add<WhitePanelWall>().Add<CurtainGlassWall>()
                    .Add<OfficeDesk>().Add<OfficeChair>().Add<CitySofa>().Add<Refrigerator>().Add<CityBed>()
                    .Add<PendantLight>().Add<StreetLamp>().Add<ShopSign>().Add<AirConditioner>()
                    .Add<Bougainvillea>().Add<FoldingTable>();
                break;
            case 23:
                shop.Add<IndustrialBulletCore>().Add<HolyBullet>().Add<DarkBullet>().Add<FireBullet>()
                    .Add<WaterBullet>().Add<IceBullet>().Add<LightningBullet>().Add<ExplosiveBullet>();
                break;
            case 24:
                shop.Add<SmartMechanicalArm>().Add<SharedBike>().Add<FoldingScooter>();
                break;
            case 26:
                shop.Add<MangoPomelo>().Add<DoubleSkinMilk>().Add<LemonTea>();
                break;
            case 27:
                shop.Add<SoyMilk>().Add<ShrimpRoll>().Add<CurryFishBalls>().Add<RoastGooseRice>()
                    .Add<MidnightChowFun>(new Condition("Mods.FracturedRefrain.SteelShudder.Night", () => SteelPlayer.Night));
                shop.Entries[^1].ReserveSlot();
                break;
        }
    }

    public override void AddShops()
    {
        if (!HasShop) return;
        NPCShop shop = new(Type);
        NPCShopDatabase.NoPylons.Add(shop.FullName);
        Stock(shop);
        shop.Register();
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = CanServe(Main.LocalPlayer) ? Language.GetTextValue("LegacyInterface.28") : "";
        button2 = Language.GetTextValue("Mods.FracturedRefrain.SteelShudder.Talk");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton && CanServe(Main.LocalPlayer)) shopName = "Shop";
        else if (CanChat()) Main.npcChatText = GetChat();
    }
}
