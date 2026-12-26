using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.CursedForest;

// Different subservers don't share static fields. The traveller carries the invitation
// between the two, bound to the parent world so it can't undo another world's choice.
public abstract class ForestToken : ModItem
{
    private string origin = "";

    public override void SaveData(TagCompound tag) => tag["Origin"] = origin;
    public override void LoadData(TagCompound tag) => origin = tag.GetString("Origin");
    public override void NetSend(BinaryWriter writer) => writer.Write(origin);
    public override void NetReceive(BinaryReader reader) => origin = reader.ReadString();

    internal static bool Carries<T>(Player player) where T : ForestToken
    {
        if (string.IsNullOrEmpty(ForestWorld.ParentId))
            return false;
        foreach (Item item in player.inventory)
            if (!item.IsAir && item.ModItem is T pass && pass.origin == ForestWorld.ParentId)
                return true;
        return false;
    }

    internal static bool Offer<T>(Player player) where T : ForestToken
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || string.IsNullOrEmpty(ForestWorld.ParentId))
            return false;
        if (Carries<T>(player))
            return true;
        var item = new Item(ModContent.ItemType<T>());
        ((T)item.ModItem).origin = ForestWorld.ParentId;
        return ForestStory.Give(player, item);
    }
}

public sealed class SeerPass : ForestToken
{
    public override string LocalizationCategory => "CursedForest.Items";
    public override string Texture => "FracturedRefrain/Common/CursedForest/SeerPass";
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.Cyan;
    }
}
