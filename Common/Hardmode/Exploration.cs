using Terraria;
using Terraria.ID;
using Terraria.Localization;

namespace FracturedRefrain.Common.Hardmode;

public sealed class WreckBrass : WorkshopMaterial { }

public sealed class MarineCrystal : WorkshopMaterial { }

public sealed class AncientPollen : WorkshopMaterial { }

public sealed class SymbioticSpore : WorkshopMaterial { }

public sealed class SunPrism : WorkshopMaterial { }

public sealed class TrapRubbing : WorkshopMaterial
{
    public override void AddRecipes() => CreateRecipe(3).AddIngredient(ItemID.Book).AddTile(TileID.Traps)
        .AddCondition(Condition.DownedPlantera)
        .AddCondition(new Condition(Language.GetText("Mods.FracturedRefrain.Foundry.Cell"),
            () => Main.LocalPlayer.HasItem(ItemID.LihzahrdPowerCell))).Register();
}
