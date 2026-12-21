using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class GrandLibraryBuilderTool : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 40;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Purple;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return null;
        if (player.altFunctionUse == 2)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                return GrandLibraryWorldSystem.TryClear(player);
            PacketHandler.Request(PacketType.GrandLibraryClearStructure);
            return true;
        }
        int x = Player.tileTargetX, y = Player.tileTargetY;
        if (Main.netMode == NetmodeID.SinglePlayer)
            return GrandLibraryWorldSystem.TryBuild(player, x, y);
        PacketHandler.RequestLibrary(PacketType.GrandLibraryBuildStructure, x, y);
        return true;
    }
}
