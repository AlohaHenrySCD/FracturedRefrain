using FracturedRefrain.Common.SteelShudder;
using FracturedRefrain.Content.NPCs.SteelShudder;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder.Tools;

internal sealed class SteelCamera : CityItem
{
    public override void Load() => CameraClerk.CameraStock += Stock;
    public override void Unload() => CameraClerk.CameraStock -= Stock;
    private static void Stock(NPCShop shop) => shop.Add<SteelCamera>();

    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 26;
        Item.maxStack = 1;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useAnimation = Item.useTime = 30;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.buyPrice(gold: 5);
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            SteelCameraSystem.Request(player);
        return true;
    }
}
