using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestStory : ModSystem
{
    internal static bool Exploring => ForestWorld.Active && !ForestWorld.Fighting;
    internal static bool RootVisible => Exploring && !ForestWorld.Resolved && !ForestWorld.Cursed;

    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Exploring || Main.GameUpdateCount % 15 != 0)
            return;

        ForestFoe.Populate();
        if (!ForestWorld.Slain)
            Place<ForestMaskedMan>(Feet(Mask));
        if (ForestWorld.Resolved)
        {
            Place<ForestSeer>(Feet(Village));
            Place<ForestVillager>(Feet(Village + 73));
            Place<ForestWeaver>(Feet(Village + 29, Floor - 10));
            Place<ForestBoatman>(Feet(Village - 46));
            return;
        }

        if (ForestWorld.Cursed)
        {
            Place<ForestEcho>(Feet(Hollow + 24));
            Place<ForestEcho>(Feet(Hollow + 25, Canopy), 1);
        }
        else
        {
            Place<ForestKeeper>(Feet(Hollow + 24));
            // The last player to wash can see the keeper and hear the return route.
            Place<ForestKeeper>(Feet(Altar - 16, Canopy), 1);
            Place<ForestHeart>(Feet(Root, Floor - 5));
            for (int i = 0; i < ForestBranch.Count; i++)
                Place<ForestBranch>(Feet(Root + (i - 1) * 6), i);
        }
    }

    internal static void Place<T>(Vector2 feet, int index = 0) where T : ModNPC
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        int type = ModContent.NPCType<T>();
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.type == type && npc.ai[0] == index)
                return;

        int slot = NPC.NewNPC(new EntitySource_Misc("ForestStory"), (int)feet.X, (int)feet.Y, type, ai0: index);
        if (slot < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: slot);
    }

    internal static void Remove(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        npc.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }

    // Called only after ForestWorld has verified the sender, world and distance.
    internal static void Interact(Player player, NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Exploring || !npc.active)
            return;

        switch (npc.ModNPC)
        {
            case ForestMaskedMan when ForestWorld.Rescued:
                Give(player, ModContent.ItemType<EmeraldLeaf>());
                break;
            case ForestMaskedMan when ForestWorld.Cursed && !ForestWorld.Resolved:
                ForestWorld.StartFight();
                break;
            case ForestSeer when ForestWorld.Slain:
                ForestWorld.InviteSeer(player);
                break;
            case ForestBranch branch when RootVisible && player.HeldItem.axe > 0:
                branch.Cut();
                break;
        }
    }

    // Leave a personal pickup at the speaker's feet even when their inventory is full.
    internal static void Give(Player player, int itemType)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || player.HasItem(itemType))
            return;

        int slot = Item.NewItem(player.GetSource_GiftOrReward(), player.Hitbox, itemType, noBroadcast: true);
        if (Main.netMode == NetmodeID.Server && slot < Main.maxItems && Main.item[slot].active && Main.item[slot].type == itemType)
        {
            Main.timeItemSlotCannotBeReusedFor[slot] = 54000;
            NetMessage.SendData(MessageID.InstancedItem, player.whoAmI, number: slot);
            Main.item[slot].active = false;
        }
    }
}

public sealed class EmeraldLeaf : ModItem
{
    public override string LocalizationCategory => "ForestStory.Items";
    public override string Texture => "FracturedRefrain/Common/CursedForest/Story/EmeraldLeaf";

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.Lime;
    }
}
