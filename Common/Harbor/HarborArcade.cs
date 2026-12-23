using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.ShamanGrove;
using FracturedRefrain.Content.Items.Tools;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

internal static class HarborArcade
{
    internal static readonly Point Door = new(3156, HarborMap.Ground);
    internal static readonly Point Center = new(6000, 220);
    internal static readonly Point Entry = Center + new Point(-18, 40);
    internal static readonly Rectangle Interior = new(Center.X - 68, Center.Y - 39, 137, 79);
    internal static bool Protected(Point tile) => HarborSystem.HasArcade && SkyAiLayout.Protection(Center).Contains(tile);
    internal static int LeafType => ModContent.ItemType<EmeraldLeaf>();
    internal static int FlameType => ModContent.ItemType<RubyFlame>();

    private static int Offered(HarborAction action) => action == HarborAction.TradeLeaf ? LeafType : FlameType;

    internal static void Trade(Player player, HarborAction action)
    {
        if (!HarborStranger.CanTrade(player))
            return;
        int slot = player.FindItem(Offered(action));
        if ((uint)slot >= 50 || player.inventory[slot].stack != 1)
            return;
        // Normal tML clients ignore SyncEquipment for their own inventory. Approve
        // one directional swap on the owner, who rechecks the exact slot before writing.
        if (Main.netMode == NetmodeID.Server && !Main.ServerSideCharacter)
        {
            ModPacket packet = HarborPackets.Create(PacketType.HarborRequest);
            packet.Write((byte)action);
            packet.Write((byte)slot);
            packet.Send(player.whoAmI);
            return;
        }
        Exchange(player, action, slot);
    }

    internal static void Exchange(Player player, HarborAction action, int slot)
    {
        if (action is not (HarborAction.TradeLeaf or HarborAction.TradeFlame) || (uint)slot >= 50)
            return;
        Item item = player.inventory[slot];
        if (item.type != Offered(action) || item.stack != 1)
            return;
        player.inventory[slot] = new Item(action == HarborAction.TradeLeaf ? FlameType : LeafType)
            { favorited = item.favorited };
        if (Main.netMode != NetmodeID.SinglePlayer)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, slot);
        if (Main.netMode == NetmodeID.Server)
            HarborSystem.Tell(player, action.ToString());
        else if (player.TalkNPC?.ModNPC is HarborStranger)
            Main.npcChatText = Terraria.Localization.Language.GetTextValue(HarborSystem.Key + action) +
                "\n" + player.TalkNPC.ModNPC.GetLocalizedValue("Hint");
    }
}
