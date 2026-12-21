using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class FirmamentDebugPrism : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 40;
        Item.height = 48;
        Item.useTime = Item.useAnimation = 20;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Cyan;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            PacketHandler.Request(player.altFunctionUse == 2 ? PacketType.FirmamentTravelRequest : PacketType.FirmamentShatterRequest);
        return true;
    }
}
