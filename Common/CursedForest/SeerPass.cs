using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.CursedForest;

// Different subservers don't share static fields. The traveller carries the invitation
// between the two, bound to the parent world so it can't undo another world's choice.
public sealed class SeerPass : ModItem
{
    private string origin = "";
    public override string LocalizationCategory => "CursedForest.Items";
    public override string Texture => $"Terraria/Images/Item_{ItemID.GoldenKey}";
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.Cyan;
        Item.color = new Color(186, 241, 255);
    }

    public override void SaveData(TagCompound tag) => tag["Origin"] = origin;
    public override void LoadData(TagCompound tag) => origin = tag.GetString("Origin");
    public override void NetSend(BinaryWriter writer) => writer.Write(origin);
    public override void NetReceive(BinaryReader reader) => origin = reader.ReadString();

    internal static bool Carries(Player player)
    {
        foreach (Item item in player.inventory)
            if (!item.IsAir && item.ModItem is SeerPass pass && pass.origin == ForestWorld.ParentId)
                return true;
        return false;
    }

    internal static void Offer(Player player)
    {
        if (Carries(player))
            return;
        var item = new Item(ModContent.ItemType<SeerPass>());
        ((SeerPass)item.ModItem).origin = ForestWorld.ParentId;
        player.QuickSpawnItem(player.GetSource_GiftOrReward(), item);
    }
}
