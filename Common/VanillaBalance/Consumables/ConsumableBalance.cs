using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Consumables;

public sealed class ConsumableBalanceBuff : GlobalBuff
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    // UpdateBuffs applies vanilla bonuses immediately before this hook. Adjust only their contribution.
    public override void Update(int type, Player player, ref int buffIndex)
    {
        switch (type)
        {
            case BuffID.MagicPower:
                player.GetDamage(DamageClass.Magic) -= 0.10f;
                break;
            case BuffID.Archery:
                player.arrowDamage *= 1.05f / 1.10f;
                break;
            case BuffID.Swiftness:
                player.moveSpeed -= 0.10f;
                break;
            case BuffID.Mining:
                player.pickSpeed += 0.10f;
                break;
            case BuffID.SugarRush:
                player.moveSpeed -= 0.10f;
                player.pickSpeed += 0.10f;
                break;
            case BuffID.Clairvoyance:
                player.GetDamage(DamageClass.Magic) -= 0.02f;
                player.GetCritChance(DamageClass.Magic) -= 2f;
                break;
            case BuffID.WellFed:
                AdjustFood(player, 0.05f, 0.05f);
                break;
            case BuffID.WellFed2:
                AdjustFood(player, 0.075f, 0.10f);
                break;
            case BuffID.WellFed3:
                AdjustFood(player, 0.10f, 0.15f);
                break;
        }
    }

    private static void AdjustFood(Player player, float bonus, float oldMining)
    {
        // The new run and mining bonuses both equal the tier's damage bonus.
        player.GetAttackSpeed(DamageClass.Melee) -= bonus;
        player.moveSpeed -= 3f * bonus;
        player.pickSpeed += oldMining - bonus;
    }

    internal static string Description(int type)
    {
        string key = type switch
        {
            BuffID.MagicPower => "MagicPower",
            BuffID.Archery => "Archery",
            BuffID.Swiftness => "Swiftness",
            BuffID.Mining => "Mining",
            BuffID.SugarRush => "SugarRush",
            BuffID.Clairvoyance => "Clairvoyance",
            BuffID.WellFed => "WellFed",
            BuffID.WellFed2 => "WellFed2",
            BuffID.WellFed3 => "WellFed3",
            _ => null
        };
        return key == null ? null : Language.GetTextValue("Mods.FracturedRefrain.ConsumableBalance." + key);
    }

    public override void ModifyBuffText(int type, ref string buffName, ref string tip, ref int rare)
    {
        string description = Description(type);
        if (description == null)
            return;
        tip = description;
        if (Main.expertMode && BuffID.Sets.IsWellFed[type])
            tip += "\n" + Lang.misc[40].Value;
    }
}

public sealed class ConsumableBalanceItem : GlobalItem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (item.type >= ItemID.Count)
            return;

        int type = item.type switch
        {
            ItemID.SliceOfCake => BuffID.SugarRush,
            ItemID.CrystalBall => BuffID.Clairvoyance,
            _ => item.buffType
        };
        string description = ConsumableBalanceBuff.Description(type);
        if (description == null)
            return;

        TooltipLine first = tooltips.Find(line => line.Mod == "Terraria" && line.Name == "Tooltip0");
        if (first == null || item.type is ItemID.SliceOfCake or ItemID.CrystalBall)
            tooltips.Add(new TooltipLine(Mod, "BuffEffect", description));
        else
            first.Text = description;
    }
}
