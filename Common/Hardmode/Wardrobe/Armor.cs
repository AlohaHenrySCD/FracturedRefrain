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
        switch ((suit, piece, variant))
        {
            case (Suit.Scale, EquipType.Head, _): player.GetCritChance(DamageClass.Melee) += 7; break;
            case (Suit.Scale, EquipType.Body, _): player.GetDamage(DamageClass.Melee) += .10f; break;
            case (Suit.Scale, EquipType.Legs, _):
                player.moveSpeed += .12f;
                player.GetAttackSpeed(DamageClass.Melee) += .06f;
                break;

            case (Suit.Tao, EquipType.Head, _): player.GetCritChance(DamageClass.Magic) += 6; break;
            case (Suit.Tao, EquipType.Body, _):
                player.GetDamage(DamageClass.Magic) += .10f;
                player.GetDamage(DamageClass.Summon) += .06f;
                break;
            case (Suit.Tao, EquipType.Legs, _):
                player.manaCost -= .08f;
                player.moveSpeed += .06f;
                break;

            case (Suit.Diver, EquipType.Head, _): player.GetCritChance(DamageClass.Generic) += 4; break;
            case (Suit.Diver, EquipType.Body, _): player.GetDamage(DamageClass.Generic) += .08f; break;
            case (Suit.Diver, EquipType.Legs, _): player.moveSpeed += .15f; break;

            case (Suit.Siren, EquipType.Head, _): player.GetDamage(DamageClass.Summon) += .06f; break;
            case (Suit.Siren, EquipType.Body, _): player.GetDamage(DamageClass.Summon) += .08f; break;
            case (Suit.Siren, EquipType.Legs, _): player.moveSpeed += .10f; break;

            case (Suit.Heavy, EquipType.Head, _): player.GetArmorPenetration(DamageClass.Melee) += 8; break;
            case (Suit.Heavy, EquipType.Body, _): player.GetDamage(DamageClass.Melee) += .14f; break;
            case (Suit.Heavy, EquipType.Legs, _):
                player.GetAttackSpeed(DamageClass.Melee) += .06f;
                player.moveSpeed += .06f;
                break;

            case (Suit.Magnet, EquipType.Head, _): player.GetCritChance(DamageClass.Ranged) += 8; break;
            case (Suit.Magnet, EquipType.Body, _): player.GetDamage(DamageClass.Ranged) += .14f; break;
            case (Suit.Magnet, EquipType.Legs, _): player.moveSpeed += .10f; break;

            case (Suit.Grove, EquipType.Head, _): player.GetArmorPenetration(DamageClass.Summon) += 6; break;
            case (Suit.Grove, EquipType.Body, _): player.GetDamage(DamageClass.Summon) += .14f; break;
            case (Suit.Grove, EquipType.Legs, _): player.moveSpeed += .08f; break;

            case (Suit.Sun, EquipType.Head, _): player.GetCritChance(DamageClass.Magic) += 7; break;
            case (Suit.Sun, EquipType.Body, _): player.GetDamage(DamageClass.Magic) += .14f; break;
            case (Suit.Sun, EquipType.Legs, _):
                player.statManaMax2 += 40;
                player.moveSpeed += .06f;
                break;

            case (Suit.Wake, EquipType.Head, 0): player.GetCritChance(DamageClass.Generic) += 8; break;
            case (Suit.Wake, EquipType.Head, 1):
                player.GetArmorPenetration(DamageClass.Generic) += 6;
                player.moveSpeed += .06f;
                break;
            case (Suit.Wake, EquipType.Body, _): player.GetDamage(DamageClass.Generic) += .14f; break;
            case (Suit.Wake, EquipType.Legs, _):
                player.moveSpeed += .08f;
                player.GetArmorPenetration(DamageClass.Generic) += 4;
                break;

            case (Suit.Masque, EquipType.Head, 0): player.GetCritChance(DamageClass.Melee) += 6; break;
            case (Suit.Masque, EquipType.Head, 1):
                player.GetCritChance(DamageClass.Magic) += 6;
                player.statManaMax2 += 40;
                break;
            case (Suit.Masque, EquipType.Head, 2): player.GetArmorPenetration(DamageClass.Ranged) += 8; break;
            case (Suit.Masque, EquipType.Head, 3): player.maxTurrets++; break;
            case (Suit.Masque, EquipType.Body, _): player.GetDamage(DamageClass.Generic) += .12f; break;
            case (Suit.Masque, EquipType.Legs, _):
                player.moveSpeed += .10f;
                player.GetDamage(DamageClass.Generic) += .06f;
                break;

            case (Suit.Art, EquipType.Head, _): player.GetCritChance(DamageClass.Generic) += 7; break;
            case (Suit.Art, EquipType.Body, _): player.GetDamage(DamageClass.Generic) += .14f; break;
            case (Suit.Art, EquipType.Legs, _):
                player.moveSpeed += .08f;
                player.GetArmorPenetration(DamageClass.Generic) += 6;
                break;

            case (Suit.Proof, EquipType.Head, _):
                player.GetCritChance(DamageClass.Generic) += 4;
                player.GetArmorPenetration(DamageClass.Generic) += 4;
                break;
            case (Suit.Proof, EquipType.Body, _): player.GetDamage(DamageClass.Generic) += .12f; break;
            case (Suit.Proof, EquipType.Legs, _): player.moveSpeed += .12f; break;

            case (Suit.Kiln, EquipType.Head, _): player.GetCritChance(DamageClass.Melee) += 8; break;
            case (Suit.Kiln, EquipType.Body, _): player.GetDamage(DamageClass.Melee) += .12f; break;
            case (Suit.Kiln, EquipType.Legs, _): player.GetAttackSpeed(DamageClass.Melee) += .08f; break;

            case (Suit.Pact, EquipType.Head, _): player.GetCritChance(DamageClass.Generic) += 5; break;
            case (Suit.Pact, EquipType.Body, _): player.GetDamage(DamageClass.Generic) += .10f; break;
            case (Suit.Pact, EquipType.Legs, _):
                player.moveSpeed += .08f;
                player.manaCost -= .06f;
                break;
        }
    }

    public override bool IsArmorSet(Item head, Item body, Item legs) => piece == EquipType.Head &&
        head.type == Type && body.ModItem is WardrobeArmor chest && chest.Family == suit &&
        legs.ModItem is WardrobeArmor boots && boots.Family == suit;

    public override void UpdateArmorSet(Player player)
    {
        var wearer = player.GetModPlayer<WardrobePlayer>();
        wearer.Set = suit;
        wearer.Variant = variant;
        // Keep maximum life on complete melee sets, including only the werewolf mask.
        switch (suit)
        {
            case Suit.Scale:
                player.statLifeMax2 += 20;
                player.GetDamage(DamageClass.Melee) += .06f;
                break;
            case Suit.Tao:
                player.GetDamage(DamageClass.Magic) += .06f;
                player.GetDamage(DamageClass.Summon) += .06f;
                break;
            case Suit.Diver:
                player.GetDamage(DamageClass.Generic) += .06f;
                player.GetArmorPenetration(DamageClass.Generic) += 4;
                break;
            case Suit.Pact:
                player.GetDamage(DamageClass.Generic) += .06f;
                player.GetCritChance(DamageClass.Generic) += 3;
                break;
            case Suit.Siren:
                player.GetDamage(DamageClass.Summon) += .04f;
                player.GetArmorPenetration(DamageClass.Summon) += 4;
                break;
            case Suit.Heavy:
                player.statLifeMax2 += 30;
                player.GetDamage(DamageClass.Melee) += .08f;
                break;
            case Suit.Magnet:
                player.GetDamage(DamageClass.Ranged) += .10f;
                player.GetArmorPenetration(DamageClass.Ranged) += 6;
                break;
            case Suit.Grove:
                player.GetDamage(DamageClass.Summon) += .08f;
                player.maxTurrets++;
                break;
            case Suit.Sun:
                player.GetDamage(DamageClass.Magic) += .08f;
                player.manaCost -= .10f;
                break;
            case Suit.Wake:
                player.GetDamage(DamageClass.Generic) += variant == 0 ? .10f : .06f;
                break;
            case Suit.Masque:
                switch (variant)
                {
                    case 0: player.statLifeMax2 += 20; break;
                    case 1: player.GetDamage(DamageClass.Magic) += .06f; break;
                    case 2: player.GetDamage(DamageClass.Ranged) += .06f; break;
                    case 3: player.GetDamage(DamageClass.Summon) += .06f; break;
                }
                break;
            case Suit.Art:
                player.GetDamage(DamageClass.Generic) += .08f;
                break;
            case Suit.Proof:
                player.GetDamage(DamageClass.Generic) += .08f;
                player.statDefense += 4;
                break;
            case Suit.Kiln:
                player.statLifeMax2 += 25;
                player.GetDamage(DamageClass.Melee) += .08f;
                break;
        }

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
