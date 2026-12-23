using FracturedRefrain.Common.Hardmode.ForgeArms;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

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

public sealed class Grimm : ModNPC
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Foundry/Grimm/Grimm";
    public override string LocalizationCategory => "Grimm.NPCs";

    // Chat state belongs solely to the local viewer. Closing the dialogue invalidates a grant.
    private ForgeWeapon preview;
    private byte option;
    private int serial;
    private int pending;
    private int pendingSlot;
    private ulong expires;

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

    public override bool CheckActive() => false;
    public override bool CanChat() => true;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
        NPC.TargetClosest();
        NPC.spriteDirection = NPC.direction;
        if (Main.netMode != NetmodeID.Server && pending != 0 &&
            (Main.GameUpdateCount >= expires || Main.LocalPlayer.talkNPC != NPC.whoAmI))
        {
            Cancel();
            if (Main.LocalPlayer.talkNPC == NPC.whoAmI)
                Main.npcChatText = Say("Retry");
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var body = TextureAssets.Npc[Type].Value;
        spriteBatch.Draw(body, NPC.Bottom - screenPos, null, drawColor, 0f,
            new Vector2(body.Width / 2f, body.Height), 1f,
            NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        return false;
    }

    public override void AddShops()
    {
        Condition restored = new(Language.GetText("Mods.FracturedRefrain.Grimm.Restored"), () => Workshop.Restored);
        NPCShop shop = new NPCShop(Type)
            .Add(ItemID.Rope)
            .Add(new Item(ItemID.ObsidianSkinPotion) { shopCustomPrice = Item.buyPrice(silver: 75) })
            .Add(new Item(ItemID.MiningPotion) { shopCustomPrice = Item.buyPrice(silver: 50) })
            .Add<EmergencyStop>(Condition.Hardmode)
            .Add<EmployeeBadge>(restored)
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

    private static string Say(string key, params object[] args) =>
        Language.GetTextValue("Mods.FracturedRefrain.Grimm." + key, args);

    private void Cancel()
    {
        pending = 0;
        preview = null;
    }

    public override string GetChat()
    {
        Cancel();
        return Say(Main.LocalPlayer.HeldItem.type == ModContent.ItemType<OverloadCore>()
            ? "Core" : Workshop.Restored ? "Reopened" : "Greeting");
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = preview == null ? Language.GetTextValue("LegacyInterface.28") : Say("Fit");
        button2 = Say(preview == null ? "Options" : "Next");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (pending != 0)
            return;
        if (firstButton && preview == null)
        {
            shopName = "Shop";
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
        if (preview != weapon || !firstButton)
        {
            option = preview == weapon ? (byte)(option + 1) : (byte)0;
            if (option == weapon.Refit)
                option++;
            if (option > 3)
            {
                Main.npcChatText = GetChat();
                return;
            }
            preview = weapon;
            Main.npcChatText = Say("Preview", p.HeldItem.Name, weapon.DescribeRefit(weapon.Refit), weapon.DescribeRefit(option));
            return;
        }

        serial = serial % 2047 + 1;
        pendingSlot = p.selectedItem;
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
            token is < 16 or > short.MaxValue || slot is < 0 or > 9 || p.selectedItem != slot ||
            p.talkNPC < 0 || p.talkNPC >= Main.maxNPCs || target > 3 ||
            p.HeldItem.ModItem is not ForgeWeapon w || w.Refit == target || w.Refit != (token & 3) ||
            w.Index != ((token >> 2) & 3) || !FoundryAccess.Has(w.Index))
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
            Main.GameUpdateCount >= smith.expires || smith.preview != p.HeldItem.ModItem)
            return;

        ForgeWeapon weapon = smith.preview;
        smith.Cancel();
        if (!weapon.TryRefit(data))
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, x);
        Main.npcChatText = Say("Installed", weapon.DescribeRefit(data));
    }
}
