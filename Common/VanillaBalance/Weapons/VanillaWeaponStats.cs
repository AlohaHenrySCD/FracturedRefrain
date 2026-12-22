using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Weapons;

public sealed class VanillaWeaponStats : GlobalItem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void SetDefaults(Item item)
    {
        item.damage = item.type switch
        {
            ItemID.Terrarian => 90,
            ItemID.TheEyeOfCthulhu => 80,
            ItemID.Kraken => 65,
            ItemID.DD2SquireBetsySword => 150,
            ItemID.InfluxWaver => 80,
            ItemID.DayBreak => 125,
            ItemID.ScourgeoftheCorruptor => 63,
            ItemID.Seedler => 45,
            ItemID.ChristmasTreeSword => 80,
            ItemID.Terragrim => 13,
            ItemID.Flamarang => 40,
            ItemID.Zenith => 210,

            ItemID.Minishark => 4,
            ItemID.Musket => 22,
            ItemID.TheUndertaker => 15,
            ItemID.Boomstick => 11,
            ItemID.DemonBow => 12,
            ItemID.TendonBow => 17,
            ItemID.BeesKnees => 21,
            ItemID.DaedalusStormbow => 30,
            ItemID.Tsunami => 45,
            ItemID.Flamethrower => 21,
            ItemID.CrystalBullet => 6,
            ItemID.IchorBullet => 11,
            ItemID.MoonlordBullet => 17,

            ItemID.LastPrism => 57,
            ItemID.BlizzardStaff => 41,
            ItemID.Razorpine => 40,
            ItemID.LaserMachinegun => 49,
            ItemID.RainbowRod => 40,
            ItemID.DemonScythe => 28,
            // The remix seed swaps these weapons' progression.
            ItemID.FlowerofFire => (int)(item.damage * 0.78f),
            ItemID.AquaScepter => (int)(item.damage * 0.9f),

            ItemID.EmpressBlade => 68,
            ItemID.StardustDragonStaff => 24,
            ItemID.MoonlordTurretStaff => 50,
            ItemID.RavenStaff => 36,
            _ => item.damage
        };

        int frames = item.type switch
        {
            ItemID.InfluxWaver => 25,
            ItemID.DayBreak => 22,
            ItemID.ChristmasTreeSword => 30,
            ItemID.BeesKnees => 35,
            ItemID.PhoenixBlaster => 20,
            ItemID.StarCannon => 18,
            ItemID.CoinGun => 12,
            _ => 0
        };
        if (frames > 0)
            item.useTime = item.useAnimation = frames;
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        const string prefix = "Mods.FracturedRefrain.WeaponBalance.";
        int tagDamage = item.type switch
        {
            ItemID.BlandWhip => 2,
            ItemID.ThornWhip => 1,
            ItemID.BoneWhip or ItemID.SwordWhip => 4,
            ItemID.RainbowWhip => 8,
            _ => 0
        };
        if (tagDamage != 0)
            Replace("Tooltip0", Language.GetTextValue(prefix + "Tag", tagDamage));

        switch (item.type)
        {
            case ItemID.SwordWhip:
                Add("TagCrit", 5);
                break;
            case ItemID.MaceWhip:
                tooltips.RemoveAll(line => line.Mod == "Terraria" && line.Name == "Tooltip0");
                Replace("Tooltip1", Language.GetTextValue(prefix + "TagCrit", 13));
                break;
            case ItemID.FireWhip:
                Replace("Tooltip2", Language.GetTextValue(prefix + "Firecracker"));
                break;
            case ItemID.YoYoGlove:
            case ItemID.YoyoBag:
                Add("SecondYoyo");
                break;
            case ItemID.CrystalBullet:
                Add("Shards");
                break;
            case ItemID.ZapinatorGray:
            case ItemID.ZapinatorOrange:
                Add("Zapinator");
                break;
        }

        if (item.damage > 0 && item.CountsAsClass(DamageClass.Summon) && !item.accessory)
            Add("CrossClass");

        void Replace(string name, string text)
        {
            TooltipLine line = tooltips.Find(line => line.Mod == "Terraria" && line.Name == name);
            if (line != null)
                line.Text = text;
        }

        void Add(string key, params object[] args) =>
            tooltips.Add(new TooltipLine(Mod, key, Language.GetTextValue(prefix + key, args)));
    }
}
