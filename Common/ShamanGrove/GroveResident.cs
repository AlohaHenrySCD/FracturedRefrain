using System;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Items.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

internal abstract class GroveResident(byte id) : ModNPC
{
    internal const int Count = 8;
    internal const byte Chief = 1;
    private static readonly int[] Types = new int[Count];
    internal static int TypeOf(int index) => Types[index];
    internal byte Id { get; } = id;
    internal int Room => Id < 5 ? HarborMap.Count + Id : -1;
    public override string LocalizationCategory => "ShamanGrove";

    public override void SetStaticDefaults()
    {
        Types[Id] = Type;
        Main.npcFrameCount[Type] = 6;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new() { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.friendly = NPC.dontTakeDamage = NPC.netAlways = true;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.width = 22;
        NPC.height = 42;
        NPC.lifeMax = 250;
        NPC.knockBackResist = NPC.npcSlots = 0;
    }

    public override bool CheckActive() => false;

    // The two street routes stop short of the fire, doors and the hidden entrance.
    internal static (int Left, int Right, int Floor) Route(int index)
    {
        if (index < 5)
        {
            Point entry = Grove.Entry(HarborMap.Count + index);
            int x = entry.X + (index is 1 or 2 ? -6 : 6);
            return (x, x, entry.Y);
        }
        return index switch
        {
            5 => (Grove.Fire.X - 14, Grove.Fire.X - 4, HarborMap.Ground),
            6 => (Grove.Fire.X + 6, Grove.Fire.X + 21, HarborMap.Ground),
            7 => (Grove.Center - 23, Grove.Center + 21, Grove.Deck),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    internal static Vector2 Start(int index)
    {
        var (left, right, floor) = Route(index);
        return new((left + right + 1) * 8, floor * 16);
    }

    internal static bool OnRoute(int x, int y, bool placing)
    {
        for (int id = 0; id < Count; id++)
        {
            var (left, right, floor) = Route(id);
            if (x >= left - 1 && x <= right + 1 && y <= floor && y >= floor - (placing ? 4 : 0))
                return true;
        }
        return false;
    }

    public override void AI()
    {
        if (!Grove.Active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                HarborResidentSystem.Remove(NPC);
            return;
        }

        var (left, right, floor) = Route(Id);
        float min = left * 16 + 8, max = right * 16 + 8;
        Vector2 feet = new(Math.Clamp(NPC.Bottom.X, min, max), floor * 16);
        if (NPC.Bottom != feet)
        {
            NPC.Bottom = feet;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }
        NPC.velocity = Vector2.Zero;
        if (Main.netMode != NetmodeID.Server)
            NPC.netOffset = Vector2.Zero;
        if (Room >= 0)
            return;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            bool talking = false;
            foreach (Player player in Main.ActivePlayers)
                if (player.TalkNPC == NPC && CanTalk(player))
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
        if (NPC.ai[2] != 0)
            return;

        // ai[0] is the next heading, ai[1] the time spent resting at this end.
        if (NPC.ai[0] == 0)
            NPC.ai[0] = Id == 6 ? -1 : 1;
        if (NPC.ai[1] > 0)
        {
            NPC.ai[1]--;
            return;
        }
        float dx = (NPC.ai[0] > 0 ? max : min) - NPC.Bottom.X;
        if (dx != 0)
            NPC.velocity.X = Math.Clamp(dx, -.75f, .75f);
        else
        {
            NPC.ai[0] *= -1;
            NPC.ai[1] = 75 + Id * 9;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        int tick = (int)(++NPC.frameCounter + Id * 19);
        int idle = tick % 140 < 9 ? 1 : 0;
        NPC.frame.Y = frameHeight * (NPC.velocity.X == 0 ? idle : 2 + tick / 10 % 4);
        NPC.spriteDirection = NPC.velocity.X == 0 || Main.LocalPlayer.TalkNPC == NPC
            ? Main.LocalPlayer.Center.X > NPC.Center.X ? 1 : -1
            : Math.Sign(NPC.velocity.X);
    }

    internal bool SameSpace(Player player)
    {
        if (!Grove.Active || player.GetModPlayer<HarborPlayer>() is not
            { InHarbor: true, Region: Grove.Region, Sailing: false } visit || visit.Room != Room)
            return false;
        Point p = player.Center.ToTileCoordinates();
        return Room >= 0 ? Grove.Interior(Room).Contains(p) :
            Grove.Village(p.X) && p.Y is >= HarborMap.Ceiling and < HarborMap.Floor;
    }

    internal bool CanTalk(Player player)
    {
        if (!NPC.active || NPC.life <= 0 || NPC.type != TypeOf(Id) || !player.active || player.dead || player.ghost ||
            !SameSpace(player) || !player.WithinRange(NPC.Center, 9 * 16))
            return false;
        var (left, right, floor) = Route(Id);
        return NPC.Bottom.Y == floor * 16 && NPC.Bottom.X >= left * 16 + 8 && NPC.Bottom.X <= right * 16 + 8;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => SameSpace(Main.LocalPlayer);
    public override Color? GetAlpha(Color drawColor) => Room < 0 || Main.netMode == NetmodeID.Server
        ? null : drawColor * ModContent.GetInstance<HarborView>().InteriorLight(Room);
    public override bool PreHoverInteract(bool mouseIntersects) => SameSpace(Main.LocalPlayer);
    public override bool CanChat() => Main.netMode != NetmodeID.Server && CanTalk(Main.LocalPlayer);

    private string Shop => Id switch
    {
        0 => "Herbs",
        2 => "Woodwork",
        3 => "Weaving",
        4 => "Spirits",
        5 => "Hearth",
        7 => "Bridge",
        _ => null
    };

    public override void AddShops()
    {
        if (Shop == null)
            return;
        NPCShop shop = new(Type, Shop);
        switch (Id)
        {
            case 0:
                shop.Add<MiasmaPotion>().Add<GroveHerbs>().Add<GroveFungus>().Add<GroveReeds>().Add<GroveShelf>();
                break;
            case 2:
                shop.Add<GroveBarkWallItem>().Add<GrovePlankWallItem>().Add<GroveBench>().Add<GroveTable>()
                    .Add<GroveChair>().Add<GroveStump>().Add<GroveLogs>();
                break;
            case 3:
                shop.Add<GroveBanner>().Add<GroveMapleWallItem>().Add<GroveGlassWallItem>();
                break;
            case 4:
                shop.Add<GroveMask>().Add<GroveTotem>().Add<GroveStoneWallItem>();
                break;
            case 5:
                shop.Add<GroveHearth>().Add<GroveLantern>();
                break;
            case 7:
                shop.Add<GroveRoad>().Add<GrovePlatform>().Add<GroveMossWallItem>();
                break;
        }
        shop.Register();
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("Mods.FracturedRefrain.ShamanGrove.Listen");
        button2 = Shop == null ? "" : Language.GetTextValue(Id == 0
            ? "Mods.FracturedRefrain.ShamanGrove.Buy" : "Mods.FracturedRefrain.ShamanGrove.Trade");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (!CanChat())
            return;
        if (firstButton)
            Main.npcChatText = GetChat();
        else if (Shop != null)
            shopName = Shop;
    }

    private int line;
    public override string GetChat()
    {
        if (Main.netMode == NetmodeID.Server || !CanChat())
            return "";
        var state = Main.LocalPlayer.GetModPlayer<GrovePlayer>();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            GrovePackets.Talk(this);
        else
        {
            GroveReply reply = state.Talk(this);
            if (reply != GroveReply.Normal)
                return this.GetLocalizedValue(reply.ToString());
        }
        string text = this.GetLocalizedValue($"Line{line}");
        line = (line + 1) % 3;
        if (Id == Chief && (state.TalkedMask | 1 << Chief) != byte.MaxValue)
            text += " " + this.GetLocalizedValue("Meet");
        return text;
    }
}

internal sealed class GroveResidentSystem : ModSystem
{
    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Grove.Active)
            return;
        int present = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not GroveResident resident)
                continue;
            int bit = 1 << resident.Id;
            if ((present & bit) != 0)
                HarborResidentSystem.Remove(npc);
            present |= bit;
        }
        for (int id = 0; id < GroveResident.Count; id++)
        {
            if ((present & (1 << id)) != 0)
                continue;
            Vector2 feet = GroveResident.Start(id);
            int slot = NPC.NewNPC(Entity.GetSource_TownSpawn(), (int)feet.X, (int)feet.Y, GroveResident.TypeOf(id));
            if (slot >= Main.maxNPCs)
                break;
            Main.npc[slot].netUpdate = true;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Player player = Main.LocalPlayer;
        if (player.TalkNPC?.ModNPC is GroveResident resident && !resident.CanTalk(player))
        {
            Main.npcChatText = "";
            player.SetTalkNPC(-1);
        }
    }
}
