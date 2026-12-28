using FracturedRefrain.Content.SkyOre;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class AetherglintSystem : ModSystem
{
    internal const string SkyBars = "FracturedRefrain:SkyBars";

    public override void AddRecipeGroups() => RecipeGroup.RegisterGroup(SkyBars, new RecipeGroup(
        () => Lang.GetItemNameValue(ItemID.CobaltBar) + " / " + Lang.GetItemNameValue(ItemID.PalladiumBar),
        ItemID.CobaltBar, ItemID.PalladiumBar));

    public override void AddRecipes()
    {
        // Legacy bars cost four ore. Neither conversion may reverse into retired materials.
        Recipe.Create(ItemID.SoulofFlight).AddIngredient<AetherglintOre>()
            .AddTile(TileID.WorkBenches).DisableDecraft().Register();
        Recipe.Create(ItemID.SoulofFlight, 4).AddIngredient<AetherglintBar>()
            .AddTile(TileID.WorkBenches).DisableDecraft().Register();
    }
}
