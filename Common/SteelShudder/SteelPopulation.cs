using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.Items.SteelShudder;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed class SteelPopulation : ModSystem
{
    private bool night;
    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !SteelLawSystem.Active) return;
        int present = 0;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is SteelResident resident)
            {
                int bit = 1 << resident.Id;
                if ((present & bit) != 0) HarborResidentSystem.Remove(npc);
                present |= bit;
            }
        for (int i = 0; i < SteelResident.Count; i++)
        {
            if ((present & 1 << i) != 0) continue;
            var (left, right, floor) = SteelResident.Route(i);
            int slot = NPC.NewNPC(Entity.GetSource_TownSpawn(), (left + right + 1) * 8, floor * 16,
                SteelResident.Types[i], ai0: 1, ai3: SteelLawSystem.NextId());
            if (slot >= Main.maxNPCs) break;
            Main.npc[slot].netUpdate = true;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || !SteelLawSystem.Active) return;
        bool changed = night != SteelPlayer.Night;
        night = SteelPlayer.Night;
        Player player = Main.LocalPlayer;
        if (player.TalkNPC?.ModNPC is not SteelResident r) return;
        if (!r.CanTalk(player) || Main.npcShop > 0 && !r.CanServe(player))
        {
            Main.SetNPCShopIndex(0);
            Main.npcChatText = "";
            player.SetTalkNPC(-1);
        }
        else if (changed && Main.npcShop > 0 && r.Room == 27)
        {
            // Only touch the reserved shelf, preserving any items sold to the vendor.
            Item[] shelf = Main.instance.shop[Main.npcShop].item;
            if (night && shelf[4].IsAir)
                shelf[4] = new Item(ModContent.ItemType<MidnightChowFun>()) { isAShopItem = true };
            else if (!night && shelf[4].ModItem is MidnightChowFun)
                shelf[4].TurnToAir();
        }
    }
}
