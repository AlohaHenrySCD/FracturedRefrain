using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Armor;

public sealed class ArmorBalanceItem : GlobalItem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    internal static string Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.FracturedRefrain.ArmorBalance." + key, args);

    public override void SetDefaults(Item item)
    {
        item.defense += item.type switch
        {
            ItemID.SquireGreatHelm => -1,
            ItemID.SquirePlating => -4,
            ItemID.SquireGreaves or ItemID.SquireAltHead => -2,
            ItemID.SquireAltShirt or ItemID.SquireAltPants => -3,
            _ => 0
        };
    }

    private static (int Mana, int Discount, int RemovedMana, int RemovedDiscount) Robe(int type) => type switch
    {
        ItemID.AmethystRobe => (20, 4, 0, 1),
        ItemID.TopazRobe => (20, 5, 20, 2),
        ItemID.SapphireRobe => (40, 6, 0, 3),
        ItemID.EmeraldRobe => (40, 7, 20, 4),
        ItemID.RubyRobe or ItemID.AmberRobe => (60, 8, 0, 5),
        ItemID.DiamondRobe => (60, 9, 20, 6),
        _ => default
    };

    public override void UpdateEquip(Item item, Player player)
    {
        switch (item.type)
        {
            case ItemID.SolarFlareHelmet:
                player.GetCritChance(DamageClass.Melee) -= 6;
                break;
            case ItemID.ShroomiteBreastplate:
                player.GetDamage(DamageClass.Ranged) -= 0.05f;
                player.GetCritChance(DamageClass.Ranged) -= 5;
                break;
            case ItemID.JungleHat or ItemID.AncientCobaltHelmet:
                player.statManaMax2 -= 20;
                player.GetCritChance(DamageClass.Magic) -= 3;
                break;
            case ItemID.JunglePants or ItemID.AncientCobaltLeggings:
                player.GetCritChance(DamageClass.Magic) -= 3;
                break;
            default:
                var robe = Robe(item.type);
                player.statManaMax2 -= robe.RemovedMana;
                player.manaCost += robe.RemovedDiscount / 100f;
                break;
        }
    }

    public override string IsArmorSet(Item head, Item body, Item legs) =>
        head.type is ItemID.JungleHat or ItemID.AncientCobaltHelmet &&
        body.type is ItemID.JungleShirt or ItemID.AncientCobaltBreastplate &&
        legs.type is ItemID.JunglePants or ItemID.AncientCobaltLeggings ? "Jungle" : "";

    public override void UpdateArmorSet(Player player, string set)
    {
        if (set == "Jungle")
        {
            player.manaCost += 0.06f;
            player.setBonus = Text("Discount", 10);
        }
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        var robe = Robe(item.type);
        foreach (TooltipLine line in tooltips)
        {
            if (line.Mod != "Terraria")
                continue;

            if (line.Name == "Tooltip0")
            {
                line.Text = item.type switch
                {
                    ItemID.SolarFlareHelmet => Text("SolarHelmet"),
                    ItemID.ShroomiteBreastplate => Text("Shroomite"),
                    ItemID.JungleHat or ItemID.AncientCobaltHelmet => Text("Mana", 20),
                    _ when robe.Mana > 0 => Text("Mana", robe.Mana),
                    _ => line.Text
                };
            }
            else if (line.Name == "Tooltip1")
            {
                if (item.type is ItemID.JungleHat or ItemID.AncientCobaltHelmet or ItemID.JunglePants or ItemID.AncientCobaltLeggings)
                    line.Text = Text("MagicCrit");
                else if (robe.Discount > 0)
                    line.Text = Text("Discount", robe.Discount);
            }
        }
    }
}
