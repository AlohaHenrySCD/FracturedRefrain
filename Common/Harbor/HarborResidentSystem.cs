using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

internal sealed class HarborResidentSystem : ModSystem
{
    public override void PostUpdateNPCs()
    {
        if (!HarborMap.Active || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int present = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not HarborResident resident)
                continue;
            int bit = 1 << resident.Id;
            if ((present & bit) != 0)
                Remove(npc);
            present |= bit;
        }

        for (int id = 0; id < HarborMap.Count; id++)
        {
            if ((present & (1 << id)) != 0)
                continue;
            Vector2 feet = HarborResident.Feet(id);
            int slot = NPC.NewNPC(Entity.GetSource_TownSpawn(), (int)feet.X, (int)feet.Y, HarborResident.TypeOf(id));
            if (slot == Main.maxNPCs)
                break;
            Main.npc[slot].netUpdate = true;
        }
    }

    internal static void Remove(NPC npc)
    {
        npc.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }

    public override void PostUpdateEverything()
    {
        // UpdateUI 在建筑完整性检查之前执行，等到本帧的破损和居民迁移都处理完再关店。
        if (Main.netMode == NetmodeID.Server)
            return;
        if (Main.netMode == NetmodeID.Server)
            return;
        Player player = Main.LocalPlayer;
        if (player.TalkNPC?.ModNPC is not HarborResident resident ||
            resident.CanChat() && (Main.npcShop == 0 || resident.CanServe(player)))
            return;

        Main.SetNPCShopIndex(0);
        Main.npcChatText = "";
        player.SetTalkNPC(-1);
    }
}

// 原生商店在本机结算。即使破损同步恰好落在 UI 更新与点击之间，也要同时拦住买和卖。
internal sealed class HarborResidentTrade : ModPlayer
{
    private bool CanTrade(NPC vendor) =>
        vendor?.ModNPC is not HarborResident resident || resident.CanServe(Player);

    public override bool CanBuyItem(NPC vendor, Item[] shopInventory, Item item) => CanTrade(vendor);
    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) => CanTrade(vendor);
}
