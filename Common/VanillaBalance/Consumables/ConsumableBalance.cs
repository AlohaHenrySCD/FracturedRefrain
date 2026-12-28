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
            case BuffID.Clairvoyance:
                player.GetDamage(DamageClass.Magic) -= 0.02f;
                player.GetCritChance(DamageClass.Magic) -= 2f;
                break;
        }
    }

    internal static string Description(int type)
    {
        string key = type switch
        {
            BuffID.MagicPower => "MagicPower",
            BuffID.Archery => "Archery",
            BuffID.Clairvoyance => "Clairvoyance",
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
            ItemID.CrystalBall => BuffID.Clairvoyance,
            _ => item.buffType
        };
        string description = ConsumableBalanceBuff.Description(type);
        if (description == null)
            return;

        TooltipLine first = tooltips.Find(line => line.Mod == "Terraria" && line.Name == "Tooltip0");
        if (first == null || item.type == ItemID.CrystalBall)
            tooltips.Add(new TooltipLine(Mod, "BuffEffect", description));
        else
            first.Text = description;
    }
}
