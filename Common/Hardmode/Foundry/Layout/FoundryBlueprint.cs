using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class FoundryBlueprint : ModItem
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Foundry/Layout/FoundryBlueprint";

    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.rare = ItemRarityID.LightRed;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 25;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.HellstoneBar, 6)
        .AddIngredient(ItemID.Chain, 12).AddIngredient(ItemID.Book)
        .AddTile(TileID.Hellforge).AddCondition(Condition.Hardmode).Register();

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
        {
            var tile = Main.MouseWorld.ToTileCoordinates();
            if (player.altFunctionUse != 2) FoundryWorld.SelectGate(tile);
            Expedition.Request(ExpeditionAction.Deploy, (byte)(player.altFunctionUse == 2 ? 1 : 0), tile.X, tile.Y);
        }
        return true;
    }
}
