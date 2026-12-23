using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class BounceBell : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 24;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = 0;
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            RehearsalPackets.Place(player, Player.tileTargetX, Player.tileTargetY);
        return true;
    }
}
