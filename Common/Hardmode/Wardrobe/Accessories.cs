using System;
using FracturedRefrain.Content.Items.Materials;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

[Flags]
public enum Trinket
{
    SpringShoes = 1 << 0,
    SpareLadder = 1 << 1,
    SkyStroll = 1 << 2,
    HoneyHarness = 1 << 3,
    IdleFlywheel = 1 << 4,
    LeadBookmark = 1 << 5,
    LastPage = 1 << 6,
    SharedSky = 1 << 7,
    SecondHeart = 1 << 8,
    FrameThirteen = 1 << 9,
    PermafrostCore = 1 << 10,
    DevilDice = 1 << 11,
    Quench = 1 << 13,
    MagmaVentricle = 1 << 12,
}

public abstract class WardrobeTrinket(Trinket effect) : ModItem
{
    public override string LocalizationCategory => "Wardrobe.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 28;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(silver: 40);
        Item.accessory = true;
    }

    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<WardrobePlayer>().Trinkets |= effect;

    protected Recipe Pattern() => CreateRecipe().AddTile(TileID.MythrilAnvil).AddCondition(Condition.Hardmode);
}

public sealed class SpringShoes() : WardrobeTrinket(Trinket.SpringShoes)
{
    public override void AddRecipes() => Pattern().AddIngredient<TideSilk>(2).AddIngredient(ItemID.Gel, 20).Register();
}

public sealed class SpareLadder() : WardrobeTrinket(Trinket.SpareLadder | Trinket.SpringShoes)
{
    public override void AddRecipes() => Pattern().AddIngredient<SpringShoes>().AddIngredient<ServicePart>(2).AddIngredient(ItemID.Rope, 50).Register();
}

public sealed class SkyStroll() : WardrobeTrinket(Trinket.SkyStroll | Trinket.SpareLadder | Trinket.SpringShoes)
{
    public override void AddRecipes() => Pattern().AddIngredient<SpareLadder>().AddIngredient(ItemID.SunStone).AddIngredient(ItemID.SoulofFlight, 10).Register();
}

public sealed class HoneyHarness() : WardrobeTrinket(Trinket.HoneyHarness)
{
    public override void AddRecipes() => Pattern().AddIngredient(ItemID.BeeWax, 8).AddIngredient(ItemID.BottledHoney, 5).Register();
}

public sealed class IdleFlywheel() : WardrobeTrinket(Trinket.IdleFlywheel)
{
    public override void AddRecipes() => Pattern().AddIngredient<ServicePart>(2).AddIngredient(ItemID.Cog, 12).Register();
}

public sealed class LeadBookmark() : WardrobeTrinket(Trinket.LeadBookmark)
{
    public override void AddRecipes() => Pattern().AddIngredient<ChewedPage>(1).AddIngredient(ItemID.Chain, 6).Register();
}

public sealed class LastPage() : WardrobeTrinket(Trinket.LastPage | Trinket.HoneyHarness | Trinket.IdleFlywheel | Trinket.LeadBookmark)
{
    public override void AddRecipes() => Pattern().AddIngredient<HoneyHarness>().AddIngredient<IdleFlywheel>()
        .AddIngredient<LeadBookmark>().AddIngredient(ItemID.Ectoplasm, 8).Register();
}

public sealed class SharedSky() : WardrobeTrinket(Trinket.SharedSky)
{
    public override void AddRecipes() => Pattern().AddIngredient<ServicePart>(2).AddIngredient(ItemID.SoulofFlight, 15).Register();
}

public sealed class SecondHeart() : WardrobeTrinket(Trinket.SecondHeart)
{
    public override void AddRecipes() => Pattern().AddIngredient(ItemID.LifeFruit, 3).AddIngredient(ItemID.LifeCrystal)
        .AddIngredient(ItemID.Ectoplasm, 4).Register();
}

public sealed class FrameThirteen() : WardrobeTrinket(Trinket.FrameThirteen)
{
    public override void AddRecipes() => Pattern().AddIngredient<FilmScrap>(2).AddIngredient(ItemID.Lens, 5).Register();
}

public sealed class PermafrostCore() : WardrobeTrinket(Trinket.PermafrostCore)
{
    public override void AddRecipes() => Pattern().AddIngredient<FrostGear>(2).AddIngredient(ItemID.IceBlock, 30).Register();
}

public sealed class FurnaceQuenchCrest() : WardrobeTrinket(Trinket.Quench);

public sealed class DevilDice() : WardrobeTrinket(Trinket.DevilDice)
{
    public override void AddRecipes() => Pattern().AddIngredient<DemonIchor>(2).AddIngredient(ItemID.Obsidian, 10)
        .AddCondition(FoundryAccess.Armor).Register();
}

public sealed class MagmaVentricle() : WardrobeTrinket(Trinket.MagmaVentricle)
{
    public override void AddRecipes() => Pattern().AddIngredient<LivingMagma>(2).AddIngredient(ItemID.HellstoneBar, 4)
        .AddCondition(FoundryAccess.Armor).Register();
}
