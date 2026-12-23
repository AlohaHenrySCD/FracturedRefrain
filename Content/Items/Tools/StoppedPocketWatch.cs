using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class StoppedPocketWatch : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 36;
        Item.rare = ItemRarityID.Blue;
    }

    public override bool CanRightClick() => Main.netMode != NetmodeID.Server &&
        Main.playerInventory && Main.npcShop == 0 && Main.LocalPlayer.talkNPC < 0 &&
        Main.LocalPlayer.chest == -1 && Main.mouseItem.IsAir && InventorySlot(Main.LocalPlayer) >= 0;

    private int InventorySlot(Player player)
    {
        for (int i = 0; i < 50; i++)
            if (ReferenceEquals(player.inventory[i], Item))
                return i;
        return -1;
    }

    public override bool ConsumeItem(Player player) => false;

    public override void RightClick(Player player)
    {
        if (CanRightClick() && player.whoAmI == Main.myPlayer)
            RabbitWatchSystem.Inspect(player, InventorySlot(player));
    }
}
