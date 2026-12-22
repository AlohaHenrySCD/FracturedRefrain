using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Utility;

public sealed class UtilityBalanceItem : GlobalItem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override bool CanUseItem(Item item, Player player) =>
        item.type != ItemID.RodofDiscord || CanUseRod(player);

    internal static bool CanUseRod(Player player)
    {
        if (player.chaosState || player.HasBuff(BuffID.ChaosState))
            return false;

        // Vanilla cannot add Chaos State if every slot holds a debuff.
        foreach (int type in player.buffType)
            if (!Main.debuff[type])
                return true;
        return false;
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        string key = item.type switch
        {
            ItemID.RodofDiscord => "Rod",
            ItemID.AsphaltBlock => "Asphalt",
            ItemID.SlimySaddle or ItemID.QueenSlimeMountSaddle => "SlimeMount",
            ItemID.TargetDummy => "Dummy",
            _ => null
        };
        if (key == null)
            return;

        string text = Language.GetTextValue("Mods.FracturedRefrain.UtilityBalance." + key);
        string lineName = item.type == ItemID.RodofDiscord ? "Tooltip1" : "Tooltip0";
        if (item.type is ItemID.AsphaltBlock or ItemID.RodofDiscord &&
            tooltips.Find(line => line.Mod == "Terraria" && line.Name == lineName) is { } tip)
            tip.Text = text;
        else
            tooltips.Add(new TooltipLine(Mod, "UtilityBalance", text));
    }
}

public sealed class ChaosStateTooltip : GlobalBuff
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void ModifyBuffText(int type, ref string buffName, ref string tip, ref int rare)
    {
        if (type == BuffID.ChaosState)
            tip = Language.GetTextValue("Mods.FracturedRefrain.UtilityBalance.ChaosState");
    }
}
