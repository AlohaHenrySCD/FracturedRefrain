using FracturedRefrain.Common.Hardmode.Foundry;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

public enum AccessoryLine { Watch, Scope, Bottle, Bell }

// Tier 0 is the separately wearable component consumed by the tier 3 recipe.
public abstract class ClassAccessory(AccessoryLine line, int tier) : ModItem
{
    private readonly AccessoryLine family = line;
    private readonly int level = tier;

    public override string LocalizationCategory => "ClassAccessories.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 36;
        Item.accessory = true;
        Item.rare = level switch
        {
            1 => ItemRarityID.LightRed,
            2 => ItemRarityID.Pink,
            3 => ItemRarityID.Yellow,
            _ => ItemRarityID.Lime
        };
        Item.value = Item.sellPrice(gold: level switch { 1 => 1, 2 => 2, 3 => 4, _ => 2 });
    }

    public override bool CanAccessoryBeEquippedWith(Item equippedItem, Item incomingItem, Player player)
    {
        // The loader asks both items. The original foundry horn is the first bell.
        ModItem other = equippedItem.ModItem == this ? incomingItem.ModItem : equippedItem.ModItem;
        if (other is ForemanHorn)
            return family != AccessoryLine.Bell || level == 0;
        if (other is not ClassAccessory accessory || accessory.family != family)
            return true;

        return (level == 0 && accessory.level is 1 or 2) ||
               (accessory.level == 0 && level is 1 or 2);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var state = player.GetModPlayer<ClassAccessoryPlayer>();
        switch (family)
        {
            case AccessoryLine.Watch:
                if (level == 0) state.Bracer = true;
                else state.Watch = level;
                break;
            case AccessoryLine.Scope:
                if (level == 0) state.Lens = true;
                else state.Scope = level;
                break;
            case AccessoryLine.Bottle:
                if (level == 0) state.Pendant = true;
                else state.Bottle = level;
                break;
            case AccessoryLine.Bell:
                if (level == 0) state.Wick = true;
                else state.Bell = level;
                break;
        }
    }

    protected Recipe Pattern() => CreateRecipe().AddTile(TileID.MythrilAnvil).AddCondition(level switch
    {
        1 => Condition.Hardmode,
        2 => Condition.DownedMechBossAll,
        _ => Condition.DownedPlantera
    });
}

public sealed class HearthWatch() : ClassAccessory(AccessoryLine.Watch, 1)
{
    public override void AddRecipes() => Pattern().AddIngredient<WreckBrass>(6).AddIngredient<EmberAsh>(8).Register();
}

public sealed class TemperedWatch() : ClassAccessory(AccessoryLine.Watch, 2)
{
    public override void AddRecipes() => Pattern().AddIngredient<HearthWatch>()
        .AddIngredient(ItemID.HallowedBar, 8).AddIngredient<SymbioticSpore>(6).Register();
}

public sealed class SolarBracer() : ClassAccessory(AccessoryLine.Watch, 0)
{
    public override void AddRecipes() => Pattern().AddIngredient<SunPrism>(6).AddIngredient<FilmScrap>(4).Register();
}

public sealed class CoronaWatch() : ClassAccessory(AccessoryLine.Watch, 3)
{
    public override void AddRecipes() => Pattern().AddIngredient<TemperedWatch>().AddIngredient<SolarBracer>().Register();
}

public sealed class BrassScope() : ClassAccessory(AccessoryLine.Scope, 1)
{
    public override void AddRecipes() => Pattern().AddIngredient<WreckBrass>(8).AddIngredient<KilnGlass>(4).Register();
}

public sealed class CanopyScope() : ClassAccessory(AccessoryLine.Scope, 2)
{
    public override void AddRecipes() => Pattern().AddIngredient<BrassScope>()
        .AddIngredient(ItemID.ChlorophyteBar, 6).AddIngredient<AncientPollen>(6).Register();
}

public sealed class PrismLens() : ClassAccessory(AccessoryLine.Scope, 0)
{
    public override void AddRecipes() => Pattern().AddIngredient<FilmScrap>(6).AddIngredient<FrostGear>(4).Register();
}

public sealed class MidnightScope() : ClassAccessory(AccessoryLine.Scope, 3)
{
    public override void AddRecipes() => Pattern().AddIngredient<CanopyScope>().AddIngredient<PrismLens>().Register();
}

public sealed class TideBottle() : ClassAccessory(AccessoryLine.Bottle, 1)
{
    public override void AddRecipes() => Pattern().AddIngredient<MarineCrystal>(8).AddIngredient<KilnGlass>(4).Register();
}

public sealed class DewdropBottle() : ClassAccessory(AccessoryLine.Bottle, 2)
{
    public override void AddRecipes() => Pattern().AddIngredient<TideBottle>()
        .AddIngredient<SymbioticSpore>(8).AddIngredient(ItemID.ChlorophyteBar, 5).Register();
}

public sealed class StarPendant() : ClassAccessory(AccessoryLine.Bottle, 0)
{
    public override void AddRecipes() => Pattern().AddIngredient(ItemID.Ectoplasm, 8).AddIngredient<FrostGear>(4).Register();
}

public sealed class MoontideBottle() : ClassAccessory(AccessoryLine.Bottle, 3)
{
    public override void AddRecipes() => Pattern().AddIngredient<DewdropBottle>().AddIngredient<StarPendant>().Register();
}

public sealed class GardenBell() : ClassAccessory(AccessoryLine.Bell, 2)
{
    public override void AddRecipes() => Pattern().AddIngredient<ForemanHorn>()
        .AddIngredient(ItemID.HallowedBar, 8).AddIngredient<AncientPollen>(6).Register();
}

public sealed class BeaconWick() : ClassAccessory(AccessoryLine.Bell, 0)
{
    public override void AddRecipes() => Pattern().AddIngredient(ItemID.Ectoplasm, 8).AddIngredient<HarvestWax>(6).Register();
}

public sealed class MidnightBell() : ClassAccessory(AccessoryLine.Bell, 3)
{
    public override void AddRecipes() => Pattern().AddIngredient<GardenBell>().AddIngredient<BeaconWick>().Register();
}
