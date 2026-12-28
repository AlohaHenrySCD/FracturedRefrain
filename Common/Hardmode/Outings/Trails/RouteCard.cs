using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class RouteCard : Exhibit
{
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Outings/Trails/{Name}";
    public override string LocalizationCategory => "Trails.Items";

    public override bool? UseItem(Player player)
    {
        if (Local(player)) PierLights.Say(player, "Retired");
        return true;
    }

    public override void AddRecipes() => Recipe.Create(ModContent.ItemType<ParkAlbum>()).AddIngredient<RouteCard>().Register();
}
