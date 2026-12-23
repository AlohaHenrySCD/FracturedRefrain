using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Materials;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public enum Suit { None, Scale, Tao, Diver, Siren, Heavy, Magnet, Grove, Sun, Wake, Masque, Art, Proof, Kiln, Pact }

public abstract class WardrobeArmor(Suit suit, EquipType piece, int defense, int tier, int variant = 0) : ModItem
{
    internal Suit Family => suit;
    public override string LocalizationCategory => "Wardrobe.Items";

    public override void SetStaticDefaults()
    {
        if (Main.netMode != NetmodeID.Server && piece == EquipType.Head)
        {
            int headSlot = EquipLoader.GetEquipSlot(Mod, Name, EquipType.Head);
            ArmorIDs.Head.Sets.DrawHead[headSlot] = false;
        }
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.defense = defense;
        Item.rare = tier;
        Item.value = Item.sellPrice(silver: 50);
    }

    public override void UpdateEquip(Player player)
    {
        player.GetDamage(DamageClass.Generic) += tier * .01f;
        if (piece == EquipType.Head)
            player.GetCritChance(DamageClass.Generic) += 5;
        else if (piece == EquipType.Body)
            player.statLifeMax2 += 20;
        else
            player.moveSpeed += .1f;
    }

    public override bool IsArmorSet(Item head, Item body, Item legs) => piece == EquipType.Head &&
        head.type == Type && body.ModItem is WardrobeArmor chest && chest.Family == suit &&
        legs.ModItem is WardrobeArmor boots && boots.Family == suit;

    public override void UpdateArmorSet(Player player)
    {
        var wearer = player.GetModPlayer<WardrobePlayer>();
        wearer.Set = suit;
        wearer.Variant = variant;
        player.setBonus = this.GetLocalization("SetBonus").Format(
            Language.GetTextValue(Main.ReversedUpDownArmorSetBonuses ? "Key.UP" : "Key.DOWN"));
    }

    public override void AddRecipes()
    {
        bool body = piece == EquipType.Body;
        bool head = piece == EquipType.Head;
        Recipe Pattern() => CreateRecipe().AddTile(TileID.MythrilAnvil).AddCondition(Condition.Hardmode);

        switch (suit)
        {
            case Suit.Scale:
            case Suit.Tao:
                Condition fate = suit == Suit.Scale
                    ? new(Language.GetText("Mods.FracturedRefrain.Wardrobe.Slay"), () => AzureLoongWorldSystem.Fate != AzureLoongFate.Spared)
                    : new(Language.GetText("Mods.FracturedRefrain.Wardrobe.Spare"), () => AzureLoongWorldSystem.Fate != AzureLoongFate.Slain);
                foreach (int bar in new[] { ItemID.TitaniumBar, ItemID.AdamantiteBar })
                {
                    Pattern().AddIngredient(bar, body ? 9 : 6).AddIngredient<AzureLoongScale>(body ? 6 : 4)
                        .AddCondition(fate).Register();
                    Pattern().AddIngredient(bar, body ? 14 : 9).AddIngredient(ItemID.SoulofLight, body ? 6 : 4)
                        .AddIngredient(ItemID.SoulofFlight, body ? 8 : 5).AddCondition(fate).Register();
                }
                break;
            case Suit.Diver:
            case Suit.Siren:
                Pattern().AddIngredient<TideSilk>(body ? 4 : 3)
                    .AddIngredient(suit == Suit.Diver ? ItemID.SharkFin : ItemID.Coral, body ? 3 : 2).Register();
                break;
            case Suit.Heavy:
            case Suit.Magnet:
                var machine = Pattern().AddIngredient<ServicePart>(3);
                if (!head)
                    machine.AddIngredient<DriveShaft>();
                machine.Register();
                break;
            case Suit.Grove:
                Pattern().AddIngredient<SymbioticSpore>(2).AddIngredient(ItemID.ChlorophyteBar, body ? 12 : 8)
                    .AddIngredient(ItemID.JungleSpores, 5).AddIngredient(ItemID.Vine, 2).Register();
                break;
            case Suit.Sun:
                Pattern().AddIngredient<SunPrism>(2).AddIngredient<FilmScrap>(body ? 4 : 3).AddIngredient(ItemID.HallowedBar, 5).Register();
                break;
            case Suit.Wake:
                Pattern().AddIngredient(ItemID.Ectoplasm, body ? 8 : 5).AddIngredient(ItemID.Bone, 20).Register();
                break;
            case Suit.Masque:
                Pattern().AddIngredient<HarvestWax>(body ? 4 : 3).AddIngredient(ItemID.SpookyWood, 30).Register();
                break;
            case Suit.Art:
            case Suit.Proof:
                var paper = Pattern().AddIngredient<ChewedPage>(2).AddIngredient<OrigamiCardstock>(body ? 2 : 1);
                if (head)
                    paper.AddIngredient<ForbiddenGraphiteCore>();
                if (body)
                    paper.AddIngredient<LooseCover>();
                paper.Register();
                break;
            case Suit.Kiln:
            case Suit.Pact:
                Pattern().AddIngredient<InfernalSteel>(body ? 6 : 3).AddIngredient<KilnGlass>(2)
                    .AddIngredient<DemonIchor>(body ? 2 : 1).AddCondition(FoundryAccess.Armor).Register();
                break;
        }
    }
}

[AutoloadEquip(EquipType.Head)]
public sealed class StormscaleHelm() : WardrobeArmor(Suit.Scale, EquipType.Head, 12, 5);
[AutoloadEquip(EquipType.Body)]
public sealed class StormscaleCoat() : WardrobeArmor(Suit.Scale, EquipType.Body, 20, 5);
[AutoloadEquip(EquipType.Legs)]
public sealed class StormscaleBoots() : WardrobeArmor(Suit.Scale, EquipType.Legs, 14, 5);

[AutoloadEquip(EquipType.Head)]
public sealed class StormcallerHelm() : WardrobeArmor(Suit.Tao, EquipType.Head, 7, 5);
[AutoloadEquip(EquipType.Body)]
public sealed class StormcallerCoat() : WardrobeArmor(Suit.Tao, EquipType.Body, 15, 5);
[AutoloadEquip(EquipType.Legs)]
public sealed class StormcallerBoots() : WardrobeArmor(Suit.Tao, EquipType.Legs, 10, 5);

[AutoloadEquip(EquipType.Head)]
public sealed class DeepDiverHelm() : WardrobeArmor(Suit.Diver, EquipType.Head, 11, 5);
[AutoloadEquip(EquipType.Body)]
public sealed class DeepDiverCoat() : WardrobeArmor(Suit.Diver, EquipType.Body, 18, 5);
[AutoloadEquip(EquipType.Legs)]
public sealed class DeepDiverBoots() : WardrobeArmor(Suit.Diver, EquipType.Legs, 12, 5);

[AutoloadEquip(EquipType.Head)]
public sealed class SirenHelm() : WardrobeArmor(Suit.Siren, EquipType.Head, 6, 5);
[AutoloadEquip(EquipType.Body)]
public sealed class SirenCoat() : WardrobeArmor(Suit.Siren, EquipType.Body, 12, 5);
[AutoloadEquip(EquipType.Legs)]
public sealed class SirenBoots() : WardrobeArmor(Suit.Siren, EquipType.Legs, 9, 5);

[AutoloadEquip(EquipType.Head)]
public sealed class DoomworksHelm() : WardrobeArmor(Suit.Heavy, EquipType.Head, 18, 7);
[AutoloadEquip(EquipType.Body)]
public sealed class DoomworksCoat() : WardrobeArmor(Suit.Heavy, EquipType.Body, 25, 7);
[AutoloadEquip(EquipType.Legs)]
public sealed class DoomworksBoots() : WardrobeArmor(Suit.Heavy, EquipType.Legs, 18, 7);

[AutoloadEquip(EquipType.Head)]
public sealed class MagneticHelm() : WardrobeArmor(Suit.Magnet, EquipType.Head, 10, 7);
[AutoloadEquip(EquipType.Body)]
public sealed class MagneticCoat() : WardrobeArmor(Suit.Magnet, EquipType.Body, 18, 7);
[AutoloadEquip(EquipType.Legs)]
public sealed class MagneticBoots() : WardrobeArmor(Suit.Magnet, EquipType.Legs, 14, 7);

[AutoloadEquip(EquipType.Head)]
public sealed class SymbioticHelm() : WardrobeArmor(Suit.Grove, EquipType.Head, 11, 7);
[AutoloadEquip(EquipType.Body)]
public sealed class SymbioticCoat() : WardrobeArmor(Suit.Grove, EquipType.Body, 19, 7);
[AutoloadEquip(EquipType.Legs)]
public sealed class SymbioticBoots() : WardrobeArmor(Suit.Grove, EquipType.Legs, 14, 7);

[AutoloadEquip(EquipType.Head)]
public sealed class SunPriestHelm() : WardrobeArmor(Suit.Sun, EquipType.Head, 13, 7);
[AutoloadEquip(EquipType.Body)]
public sealed class SunPriestCoat() : WardrobeArmor(Suit.Sun, EquipType.Body, 20, 7);
[AutoloadEquip(EquipType.Legs)]
public sealed class SunPriestBoots() : WardrobeArmor(Suit.Sun, EquipType.Legs, 15, 7);

[AutoloadEquip(EquipType.Head)]
public sealed class UndertakerHelm() : WardrobeArmor(Suit.Wake, EquipType.Head, 12, 8);
[AutoloadEquip(EquipType.Body)]
public sealed class UndertakerCoat() : WardrobeArmor(Suit.Wake, EquipType.Body, 21, 8);
[AutoloadEquip(EquipType.Legs)]
public sealed class UndertakerBoots() : WardrobeArmor(Suit.Wake, EquipType.Legs, 15, 8);
[AutoloadEquip(EquipType.Head)]
public sealed class UndertakerMourningVeil() : WardrobeArmor(Suit.Wake, EquipType.Head, 12, 8, 1);

[AutoloadEquip(EquipType.Head)]
public sealed class MasqueradeHelm() : WardrobeArmor(Suit.Masque, EquipType.Head, 14, 8);
[AutoloadEquip(EquipType.Body)]
public sealed class MasqueradeCoat() : WardrobeArmor(Suit.Masque, EquipType.Body, 22, 8);
[AutoloadEquip(EquipType.Legs)]
public sealed class MasqueradeBoots() : WardrobeArmor(Suit.Masque, EquipType.Legs, 15, 8);
[AutoloadEquip(EquipType.Head)]
public sealed class MasqueradeWitchMask() : WardrobeArmor(Suit.Masque, EquipType.Head, 14, 8, 1);
[AutoloadEquip(EquipType.Head)]
public sealed class MasqueradeScarecrowMask() : WardrobeArmor(Suit.Masque, EquipType.Head, 14, 8, 2);
[AutoloadEquip(EquipType.Head)]
public sealed class MasqueradePumpkingMask() : WardrobeArmor(Suit.Masque, EquipType.Head, 14, 8, 3);

[AutoloadEquip(EquipType.Head)]
public sealed class MasterpieceHelm() : WardrobeArmor(Suit.Art, EquipType.Head, 14, 8);
[AutoloadEquip(EquipType.Body)]
public sealed class MasterpieceCoat() : WardrobeArmor(Suit.Art, EquipType.Body, 21, 8);
[AutoloadEquip(EquipType.Legs)]
public sealed class MasterpieceBoots() : WardrobeArmor(Suit.Art, EquipType.Legs, 16, 8);

[AutoloadEquip(EquipType.Head)]
public sealed class ProofreaderHelm() : WardrobeArmor(Suit.Proof, EquipType.Head, 16, 8);
[AutoloadEquip(EquipType.Body)]
public sealed class ProofreaderCoat() : WardrobeArmor(Suit.Proof, EquipType.Body, 23, 8);
[AutoloadEquip(EquipType.Legs)]
public sealed class ProofreaderBoots() : WardrobeArmor(Suit.Proof, EquipType.Legs, 17, 8);

[AutoloadEquip(EquipType.Head)]
public sealed class InfernalPlateHelm() : WardrobeArmor(Suit.Kiln, EquipType.Head, 15, 6);
[AutoloadEquip(EquipType.Body)]
public sealed class InfernalPlateCoat() : WardrobeArmor(Suit.Kiln, EquipType.Body, 22, 6);
[AutoloadEquip(EquipType.Legs)]
public sealed class InfernalPlateBoots() : WardrobeArmor(Suit.Kiln, EquipType.Legs, 15, 6);

[AutoloadEquip(EquipType.Head)]
public sealed class DemonPactHelm() : WardrobeArmor(Suit.Pact, EquipType.Head, 10, 6);
[AutoloadEquip(EquipType.Body)]
public sealed class DemonPactCoat() : WardrobeArmor(Suit.Pact, EquipType.Body, 17, 6);
[AutoloadEquip(EquipType.Legs)]
public sealed class DemonPactBoots() : WardrobeArmor(Suit.Pact, EquipType.Legs, 11, 6);
