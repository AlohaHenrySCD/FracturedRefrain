using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Accessories;

public sealed class AccessoryBalanceItem : GlobalItem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    private static bool IsGlove(int type) => type is ItemID.FeralClaws or ItemID.PowerGlove
        or ItemID.BerserkerGlove or ItemID.MechanicalGlove or ItemID.FireGauntlet;

    public override void UpdateAccessory(Item item, Player player, bool hideVisual)
    {
        AccessoryBalancePlayer effects = player.GetModPlayer<AccessoryBalancePlayer>();
        switch (item.type)
        {
            case ItemID.EmpressFlightBooster:
                effects.Insignia = true;
                break;
            case ItemID.BlackBelt:
            case ItemID.MasterNinjaGear:
                effects.Ninja = true;
                break;
            case ItemID.SniperScope:
                player.GetDamage(DamageClass.Ranged) -= 0.10f;
                player.GetCritChance(DamageClass.Ranged) += 2f;
                effects.SniperScope = true;
                break;
            case ItemID.ReconScope:
                player.GetDamage(DamageClass.Ranged) += 0.05f;
                player.GetCritChance(DamageClass.Ranged) -= 5f;
                break;
            default:
                if (IsGlove(item.type))
                {
                    // Each vanilla glove adds 12%. Keep only the first, regardless of slot order.
                    if (effects.GloveSpeedApplied)
                        player.GetAttackSpeed(DamageClass.Melee) -= 0.12f;
                    effects.GloveSpeedApplied = true;
                }
                break;
        }
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        static string Text(string key) => Language.GetTextValue("Mods.FracturedRefrain.AccessoryBalance." + key);
        void Replace(int index, string key)
        {
            TooltipLine line = tooltips.Find(line => line.Mod == "Terraria" && line.Name == "Tooltip" + index);
            if (line != null)
                line.Text = Text(key);
        }

        switch (item.type)
        {
            case ItemID.EmpressFlightBooster:
                Replace(0, "Flight");
                Replace(1, "Mobility");
                break;
            case ItemID.BlackBelt:
            case ItemID.BrainOfConfusion:
            case ItemID.MasterNinjaGear:
                Replace(item.type == ItemID.MasterNinjaGear ? 1 : 0, "Dodge");
                break;
            case ItemID.SniperScope:
                Replace(1, "SniperScope");
                break;
            case ItemID.ReconScope:
                Replace(1, "ReconScope");
                break;
            case ItemID.SunStone:
            case ItemID.MoonStone:
                Replace(1, "StoneBonuses");
                break;
            case ItemID.CelestialStone:
            case ItemID.CelestialShell:
                Replace(item.type == ItemID.CelestialShell ? 2 : 0, "StoneDamage");
                break;
            default:
                if (IsGlove(item.type))
                    tooltips.Add(new TooltipLine(Mod, "GloveSpeed", Text("Gloves")));
                break;
        }
    }
}
