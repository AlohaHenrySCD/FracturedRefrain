using FracturedRefrain.Common.Hardmode.ForgeArms;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.Localization;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class GrimmResidence : ModSystem
{
    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 120 != 0 ||
            !ShatteredFirmamentSystem.InMainWorld || FoundryWorld.Bounds.IsEmpty ||
            NPC.AnyNPCs(ModContent.NPCType<Grimm>()))
            return;

        Point locker = FoundryWorld.Node(StationKind.Locker);
        if (!FoundryWorld.Bounds.Contains(locker) || !WorldGen.InWorld(locker.X + 3, locker.Y + 2, 10))
            return;

        int slot = NPC.NewNPC(new EntitySource_WorldEvent(), locker.X * 16 + 56, (locker.Y + 2) * 16,
            ModContent.NPCType<Grimm>());
        if (slot < Main.maxNPCs)
            Main.npc[slot].netUpdate = true;
    }
}

// Vanilla town head drawing skips Grimm because he doesn't use town housing.
public sealed class GrimmMap : ModMapLayer
{
    public override Position GetDefaultPosition() => new Before(IMapLayer.Pings);

    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (Main.netMode == NetmodeID.Server || !ShatteredFirmamentSystem.InMainWorld) return;
        int slot = NPC.FindFirstNPC(ModContent.NPCType<Grimm>());
        if (slot < 0) return;

        NPC smith = Main.npc[slot];
        int head = NPC.TypeToDefaultHeadIndex(smith.type);
        if (head < 0 || !TextureAssets.NpcHead[head].IsLoaded) return;
        if (context.Draw(TextureAssets.NpcHead[head].Value, smith.Center / 16f, Color.White,
            new SpriteFrame(1, 1, 0, 0), 1f, 1.25f, Alignment.Center,
            smith.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None).IsMouseOver)
            text = smith.TypeName;
    }
}

[AutoloadHead]
public sealed class Grimm : ModNPC
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Foundry/Grimm/Grimm";
    public override string LocalizationCategory => "Grimm.NPCs";

    // Chat state belongs solely to the local viewer. Closing the dialogue invalidates a grant.
    internal ForgeWeapon Preview { get; private set; }
    internal bool Waiting => pending != 0;
    private byte option;
    private int serial;
    private int pending;
    private int pendingSlot;
    private ulong expires;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 3;
        // Unlock the bestiary by talking to Grimm. He cannot be killed and needs no house.
        NPCID.Sets.ActsLikeTownNPC[Type] = true;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 18;
        NPC.height = 40;
        NPC.lifeMax = 250;
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.friendly = NPC.dontTakeDamage = NPC.lavaImmune = true;
        NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheUnderworld);
        entry.Info.Add(new FlavorTextBestiaryInfoElement(this.GetLocalizationKey("Bestiary")));
    }

    public override bool CheckActive() => false;
    public override bool CanChat() => true;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
        NPC.TargetClosest();
        NPC.spriteDirection = NPC.direction;
        if (Main.netMode != NetmodeID.Server && Preview != null &&
            (Waiting && Main.GameUpdateCount >= expires || Main.LocalPlayer.talkNPC != NPC.whoAmI ||
             Main.LocalPlayer.HeldItem.ModItem != Preview || Main.LocalPlayer.selectedItem != pendingSlot))
        {
            bool interrupted = Waiting;
            Cancel();
            if (Main.LocalPlayer.talkNPC == NPC.whoAmI)
                Main.npcChatText = interrupted ? Say("Retry") : GetChat();
        }
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode == NetmodeID.Server) return;
        // Two breaths in six seconds, with a short blink during the first rest.
        uint tick = NPC.IsABestiaryIconDummy ? 0u : Main.GameUpdateCount % 360u;
        int frame = tick is >= 60 and < 66 ? 1 : tick % 180 >= 110 ? 2 : 0;
        NPC.frame.Y = frame * frameHeight;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        // Let the bestiary frame and scale its dummy independently of the world foot anchor.
        if (NPC.IsABestiaryIconDummy) return true;
        var body = TextureAssets.Npc[Type].Value;
        spriteBatch.Draw(body, NPC.Bottom - screenPos, NPC.frame, drawColor, 0f,
            new Vector2(NPC.frame.Width / 2f, NPC.frame.Height), 1f,
            NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        return false;
    }

    public override void AddShops()
    {
        Condition restored = new(Language.GetText("Mods.FracturedRefrain.Grimm.Restored"), () => Workshop.Restored);
        Condition powered = new(Language.GetText("Mods.FracturedRefrain.Grimm.Powered"), () => Workshop.Powered);
        NPCShop shop = new NPCShop(Type)
            .Add(ItemID.Rope)
            .Add(new Item(ItemID.ObsidianSkinPotion) { shopCustomPrice = Item.buyPrice(silver: 75) })
            .Add(new Item(ItemID.MiningPotion) { shopCustomPrice = Item.buyPrice(silver: 50) })
            .Add<EmergencyStop>(Condition.Hardmode)
            .Add<EmployeeBadge>(powered)
            .Add(ItemID.Wrench, restored)
            .Add(ItemID.Wire, restored)
            .Add(ItemID.Cog, restored)
            .Add(ItemID.ConveyorBeltLeft, restored)
            .Add(ItemID.ConveyorBeltRight, restored);
        shop.Add(new Item(ItemID.ObsidianBrick) { shopCustomPrice = Item.buyPrice(copper: 50) }, restored);
        foreach (int furniture in new[] { ItemID.ObsidianDoor, ItemID.ObsidianTable, ItemID.ObsidianChair,
            ItemID.ObsidianWorkBench, ItemID.ObsidianBed, ItemID.ObsidianClock, ItemID.ObsidianLantern,
            ItemID.ObsidianSofa, ItemID.ObsidianBookcase, ItemID.ObsidianChandelier })
            shop.Add(new Item(furniture) { shopCustomPrice = Item.buyPrice(gold: 1) }, restored);
        shop.Register();
    }

    internal static string Say(string key, params object[] args) =>
        Language.GetTextValue("Mods.FracturedRefrain.Grimm." + key, args);

    private void Cancel()
    {
        pending = 0;
        Preview = null;
    }

    public override string GetChat()
    {
        Cancel();
        if (Main.LocalPlayer.HeldItem.type == ModContent.ItemType<OverloadCore>())
            return Say("Core");
        return Say(Main.rand.Next(7) switch
        {
            0 => "Furnace",
            1 => "Scrap",
            2 => "Badge",
            3 => "Chief",
            4 => "Tea",
            _ => Workshop.Restored ? "Reopened" : "Greeting",
        });
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("LegacyInterface.28");
        button2 = Say(Preview == null ? "Options" : "Close");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (Waiting || Main.netMode == NetmodeID.Server) return;
        if (firstButton)
        {
            Cancel();
            shopName = "Shop";
            return;
        }
        if (Preview != null)
        {
            Main.npcChatText = GetChat();
            return;
        }

        Player p = Main.LocalPlayer;
        if (p.selectedItem is < 0 or > 9 || p.HeldItem.ModItem is not ForgeWeapon weapon)
        {
            Cancel();
            Main.npcChatText = Say("Instructions");
            return;
        }
        if (!Main.hardMode || !FoundryAccess.Has(weapon.Index))
        {
            Cancel();
            Main.npcChatText = Say("Locked");
            return;
        }
        Preview = weapon;
        pendingSlot = p.selectedItem;
        Main.npcChatText = Say("Preview");
    }

    internal void Install(byte target)
    {
        if (Main.netMode == NetmodeID.Server || Waiting || Preview == null) return;
        Player p = Main.LocalPlayer;
        ForgeWeapon weapon = Preview;
        if (p.HeldItem.ModItem != weapon || p.selectedItem != pendingSlot ||
            !FoundryRules.CanRefit(weapon.Refit, target)) return;
        option = target;
        serial = serial % 2047 + 1;
        pending = (serial << 4) | (weapon.Index << 2) | weapon.Refit;
        expires = Main.GameUpdateCount + 180;
        Main.npcChatText = Say("Wait");
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, p.selectedItem);
        Expedition.Request(ExpeditionAction.Refit, option, pendingSlot, pending);
        // Single-player auto-pause can stop both the request limiter and the timeout clock.
        if (Main.netMode == NetmodeID.SinglePlayer && pending != 0)
        {
            Cancel();
            Main.npcChatText = Say("Retry");
        }
    }

    private static bool Valid(Player p, byte target, int slot, int token, out Grimm grimm)
    {
        grimm = null;
        if (!p.active || p.dead || p.ghost || p.CCed || p.noItems || !Main.hardMode ||
            slot is < 0 or > 9 || p.selectedItem != slot || p.talkNPC < 0 || p.talkNPC >= Main.maxNPCs ||
            p.HeldItem.ModItem is not ForgeWeapon w || !FoundryAccess.Has(w.Index) ||
            !WorkshopRules.MatchesRefit(target, slot, token, w.Index, w.Refit))
            return false;

        NPC smith = Main.npc[p.talkNPC];
        grimm = smith.ModNPC as Grimm;
        return smith.active && grimm != null && p.Distance(smith.Center) <= 144 &&
            FoundryWorld.Bounds.Contains(smith.Center.ToTileCoordinates());
    }

    internal static void Refit(Player p, byte data, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Valid(p, data, x, y, out _))
            return;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Grant(data, x, y);
            return;
        }

        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.RefitGrant);
        packet.Write(data);
        packet.Write((short)x);
        packet.Write((short)y);
        packet.Send(p.whoAmI);
    }

    internal static void Grant(byte data, int x, int y)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Player p = Main.LocalPlayer;
        if (!Valid(p, data, x, y, out Grimm smith) || smith.pending != y || smith.pendingSlot != x || smith.option != data ||
            Main.GameUpdateCount >= smith.expires || smith.Preview != p.HeldItem.ModItem)
            return;

        ForgeWeapon weapon = smith.Preview;
        smith.Cancel();
        if (!weapon.TryRefit(data))
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, x);
        Main.npcChatText = Say("Installed", weapon.DescribeRefit(data));
    }
}
